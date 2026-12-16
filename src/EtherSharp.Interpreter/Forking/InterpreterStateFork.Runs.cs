using EtherSharp.Interpreter.Runtime;
using System.Diagnostics;

namespace EtherSharp.Interpreter.Forking;

public sealed partial class InterpreterStateFork
{
    internal sealed class RunState
    {
        public HashSet<RunParticipant> Participants { get; } = [];
        public HashSet<HostRequest>? OptionalRequests { get; set; }
        public bool IsFetching { get; set; }
    }

    internal closed class RunParticipant
    {
        public required RunState Run { get; init; }
        public Program? Parent { get; init; }

        public virtual void Attach() { }
        public virtual void Detach() { }

        internal sealed class Lane(InterpreterRuntime interpreter) : RunParticipant
        {
            private TaskCompletionSource? _completion;

            public InterpreterRuntime Interpreter { get; } = interpreter;
            public CancellationToken CancellationToken { get; init; }
            public List<HostRequest>? Requests { get; private set; }

            public override void Attach()
                => Interpreter.Participant = this;

            public override void Detach()
                => Interpreter.Participant = null;

            public TaskCompletionSource SetRequests(List<HostRequest> requests)
            {
                if(Requests is not null || _completion is not null)
                {
                    throw new InvalidOperationException("An interpreter cannot have multiple concurrent upstream requests.");
                }

                Requests = requests;
                _completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return _completion;
            }

            public void CompleteRequests()
            {
                var completion = _completion
                    ?? throw new InvalidOperationException("A pending request must have a completion source.");
                Requests = null;
                _completion = null;
                completion.TrySetResult();
            }

            public void FailRequests(Exception exception)
            {
                var completion = _completion
                    ?? throw new InvalidOperationException("A pending request must have a completion source.");
                Requests = null;
                _completion = null;
                completion.TrySetException(exception);
            }
        }

        internal sealed class Program : RunParticipant
        {
            public int RemainingChildren { get; set; }
        }
    }

    private RunState? _runState;

    internal ValueTask EnsureCachedAsync(
        InterpreterRuntime interpreter,
        ReadOnlySpan<HostRequest?> requests,
        ReadOnlySpan<HostRequest> optionalRequests = default
    )
    {
        TaskCompletionSource completion;
        HostRequestBatch? batch;
        RunState run;
        lock(_lock)
        {
            var participant = interpreter.Participant
                ?? throw new InvalidOperationException("Interpreter operations must execute through a structured fork run.");
            run = participant.Run;

            // Direct host calls from precompiles can include already cached requests.
            List<HostRequest>? missing = null;
            foreach(var request in requests)
            {
                if(request is not null && !Cache.Contains(request))
                {
                    (missing ??= [with(capacity: requests.Length)]).Add(request);
                }
            }

            if(missing is null)
            {
                return ValueTask.CompletedTask;
            }

            participant.CancellationToken.ThrowIfCancellationRequested();
            completion = participant.SetRequests(missing);

            // Only required reads block a lane. Prefetches are shared across the run.
            foreach(var request in optionalRequests)
            {
                if(!Cache.Contains(request))
                {
                    _ = (run.OptionalRequests ??= []).Add(request);
                }
            }

            batch = TakeBatchIfReady(run);
        }

        Dispatch(run, batch);

        // A provider can complete the batch during dispatch without interrupting the lane.
        if(!completion.Task.IsCompleted)
        {
            interpreter.RecordInterruption();
        }

        return new ValueTask(completion.Task);
    }

    // Must be called while holding the lock. Returns the pending requests once every participant is blocked.
    private static HostRequestBatch? TakeBatchIfReady(RunState run)
    {
        if(run.IsFetching)
        {
            return null;
        }

        HashSet<HostRequest> required = [];
        foreach(var participant in run.Participants)
        {
            switch(participant)
            {
                case RunParticipant.Program { RemainingChildren: > 0 }:
                    continue;
                case RunParticipant.Lane { Requests: { } pending }:
                    required.UnionWith(pending);
                    break;
                default:
                    return null;
            }
        }

        if(required.Count == 0)
        {
            return null;
        }

        run.IsFetching = true;
        if(run.OptionalRequests is not { Count: > 0 } optional)
        {
            return new HostRequestBatch(required.ToArray(), required.Count);
        }

        optional.ExceptWith(required);
        var requests = new HostRequest[required.Count + optional.Count];
        required.CopyTo(requests);
        optional.CopyTo(requests, required.Count);
        optional.Clear();
        return new HostRequestBatch(requests, required.Count);
    }

    // Must be called without holding the lock
    private void Dispatch(RunState run, HostRequestBatch? batch)
    {
        if(batch is { } ready)
        {
            _ = ResolveAsync(run, ready);
        }
    }

    private async Task ResolveAsync(RunState run, HostRequestBatch batch)
    {
        HostRequestBatch? nextBatch = null;
        try
        {
            var results = await _dataProvider.FetchAsync(Context, batch);

            lock(_lock)
            {
                foreach(var result in results)
                {
                    Cache.Store(result);
                }

                bool madeProgress = false;
                foreach(var participant in run.Participants)
                {
                    if(participant is not RunParticipant.Lane { Requests: { } requests } lane)
                    {
                        continue;
                    }

                    madeProgress |= requests.RemoveAll(Cache.Contains) != 0;
                    if(requests.Count == 0)
                    {
                        lane.CompleteRequests();
                    }
                }

                if(!madeProgress)
                {
                    throw new InvalidOperationException("The data provider did not resolve any pending value.");
                }

                // Unanswered requests remain pending. Retry immediately if every lane is still blocked;
                // otherwise a released interpreter will trigger the next batch when it blocks or completes.
                run.IsFetching = false;
                nextBatch = TakeBatchIfReady(run);
            }
        }
        catch(Exception exception)
        {
            lock(_lock)
            {
                foreach(var participant in run.Participants)
                {
                    if(participant is RunParticipant.Lane { Requests: not null } lane)
                    {
                        lane.FailRequests(exception);
                    }
                }

                run.IsFetching = false;
            }
        }

        Dispatch(run, nextBatch);
    }

    /// <summary>Runs one composable run in a structured batching scope.</summary>
    public Task<TResult> RunAsync<TResult>(InterpreterRun<TResult> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return RunRootAsync(context => context.RunAsync(run));
    }

    /// <summary>Runs an arbitrary number of homogeneous composable runs concurrently.</summary>
    public Task<TResult[]> RunAsync<TResult>(
        params InterpreterRun<TResult>[] runs
    ) => RunRootAsync(context => context.RunAsync(runs));

    /// <summary>Runs two composable runs concurrently in a structured batching scope.</summary>
    public Task<(T1 First, T2 Second)> RunAsync<T1, T2>(
        InterpreterRun<T1> first,
        InterpreterRun<T2> second
    ) => RunRootAsync(context => context.RunAsync(first, second));

    /// <summary>Runs three composable runs concurrently in a structured batching scope.</summary>
    public Task<(T1 First, T2 Second, T3 Third)> RunAsync<T1, T2, T3>(
        InterpreterRun<T1> first,
        InterpreterRun<T2> second,
        InterpreterRun<T3> third
    ) => RunRootAsync(context => context.RunAsync(first, second, third));

    /// <summary>Runs four composable runs concurrently in a structured batching scope.</summary>
    public Task<(T1 First, T2 Second, T3 Third, T4 Fourth)> RunAsync<T1, T2, T3, T4>(
        InterpreterRun<T1> first,
        InterpreterRun<T2> second,
        InterpreterRun<T3> third,
        InterpreterRun<T4> fourth
    ) => RunRootAsync(context => context.RunAsync(first, second, third, fourth));

    private async Task<TResult> RunRootAsync<TResult>(Func<InterpreterRunContext, ValueTask<TResult>> execute)
    {
        RunParticipant.Program root;
        lock(_lock)
        {
            if(_runState is not null)
            {
                throw new InvalidOperationException("Another interpreter run is already active on this fork.");
            }

            var runState = new RunState();
            root = new RunParticipant.Program { Run = runState };
            _ = runState.Participants.Add(root);
            _runState = runState;
        }

        try
        {
            return await execute(new InterpreterRunContext(this, root));
        }
        finally
        {
            lock(_lock)
            {
                _runState = null;
            }
        }
    }

    internal RunParticipant[] AddChildRuns(
        RunParticipant.Program parent,
        params ReadOnlySpan<InterpreterRun> definitions
    )
    {
        lock(_lock)
        {
            if(_runState != parent.Run || !_runState.Participants.Contains(parent))
            {
                throw new InvalidOperationException("The run context is no longer active.");
            }
            if(parent.RemainingChildren != 0)
            {
                throw new InvalidOperationException("The run context already has child work in progress.");
            }

            var participants = new RunParticipant[definitions.Length];
            HashSet<InterpreterRuntime> uniqueInterpreters = [];
            for(int i = 0; i < participants.Length; i++)
            {
                var definition = definitions[i]
                    ?? throw new ArgumentException("A run cannot be null.", nameof(definitions));
                switch(definition.CreateParticipant(parent))
                {
                    case RunParticipant.Lane lane when lane.Interpreter.Fork != this:
                        throw new ArgumentException("Every interpreter run must belong to this fork.");
                    case RunParticipant.Lane lane
                        when lane.Interpreter.Participant is not null
                        || !uniqueInterpreters.Add(lane.Interpreter):
                        throw new InvalidOperationException("An interpreter can occur only once in a structured run.");
                    case RunParticipant value:
                        participants[i] = value;
                        break;
                }
            }

            foreach(var participant in participants)
            {
                participant.Attach();
                _ = parent.Run.Participants.Add(participant);
            }

            parent.RemainingChildren = participants.Length;
            return participants;
        }
    }

    internal void CompleteParticipant(RunParticipant participant)
    {
        HostRequestBatch? batch;
        lock(_lock)
        {
            if(participant is RunParticipant.Lane { Requests: not null }
                || participant is RunParticipant.Program { RemainingChildren: not 0 })
            {
                throw new InvalidOperationException("A waiting structured run participant cannot complete.");
            }

            if(!participant.Run.Participants.Remove(participant))
            {
                throw new InvalidOperationException("The participant is not active in this run.");
            }

            participant.Detach();

            if(participant.Parent is { } parent)
            {
                Debug.Assert(parent.RemainingChildren > 0);
                parent.RemainingChildren--;
            }

            batch = TakeBatchIfReady(participant.Run);
        }

        Dispatch(participant.Run, batch);
    }
}
