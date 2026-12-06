using EtherSharp.Interpreter.Runtime;
using EtherSharp.Interpreter.Runtime.ExecutionSpecs;

namespace EtherSharp.Interpreter.Forking;

/// <summary>
/// Schedules nested interpreter work within one structured fork run.
/// </summary>
/// <remarks>
/// Arbitrary awaits performed by a program or lane remain active batching participants. Such awaits
/// must not depend on state reads that the active participant prevents from being dispatched.
/// </remarks>
public sealed class InterpreterRunContext
{
    private readonly InterpreterStateFork _fork;
    private readonly InterpreterStateFork.RunParticipant.Program _participant;

    internal InterpreterRunContext(
        InterpreterStateFork fork,
        InterpreterStateFork.RunParticipant.Program participant
    )
    {
        _fork = fork;
        _participant = participant;
    }

    /// <summary>Creates an interpreter belonging to this context's fork.</summary>
    public IInterpreter CreateInterpreter(
        InterpreterExecutionSpec? executionSpec = null,
        InterpreterResourceLimits? resourceLimits = null
    ) => _fork.CreateInterpreter(executionSpec, resourceLimits);

    /// <summary>Clones an idle interpreter belonging to this context's fork.</summary>
    public IInterpreter CloneInterpreter(IInterpreter source)
        => _fork.CloneInterpreter(source);

    /// <summary>Runs one child run.</summary>
    public async ValueTask<TResult> RunAsync<TResult>(InterpreterRun<TResult> run)
    {
        var participants = _fork.AddChildRuns(_participant, run);
        return await run.ExecuteAsync(_fork, participants[0]);
    }

    /// <summary>Runs two child runs concurrently.</summary>
    public async ValueTask<(T1 First, T2 Second)> RunAsync<T1, T2>(
        InterpreterRun<T1> first,
        InterpreterRun<T2> second
    )
    {
        var participants = _fork.AddChildRuns(_participant, first, second);
        var firstTask = first.ExecuteAsync(_fork, participants[0]);
        var secondTask = second.ExecuteAsync(_fork, participants[1]);
        await Task.WhenAll(firstTask, secondTask);
        return (await firstTask, await secondTask);
    }

    /// <summary>Runs three child runs concurrently.</summary>
    public async ValueTask<(T1 First, T2 Second, T3 Third)> RunAsync<T1, T2, T3>(
        InterpreterRun<T1> first,
        InterpreterRun<T2> second,
        InterpreterRun<T3> third
    )
    {
        var participants = _fork.AddChildRuns(_participant, first, second, third);
        var firstTask = first.ExecuteAsync(_fork, participants[0]);
        var secondTask = second.ExecuteAsync(_fork, participants[1]);
        var thirdTask = third.ExecuteAsync(_fork, participants[2]);
        await Task.WhenAll(firstTask, secondTask, thirdTask);
        return (await firstTask, await secondTask, await thirdTask);
    }

    /// <summary>Runs four child runs concurrently.</summary>
    public async ValueTask<(T1 First, T2 Second, T3 Third, T4 Fourth)> RunAsync<T1, T2, T3, T4>(
        InterpreterRun<T1> first,
        InterpreterRun<T2> second,
        InterpreterRun<T3> third,
        InterpreterRun<T4> fourth
    )
    {
        var participants = _fork.AddChildRuns(_participant, first, second, third, fourth);
        var firstTask = first.ExecuteAsync(_fork, participants[0]);
        var secondTask = second.ExecuteAsync(_fork, participants[1]);
        var thirdTask = third.ExecuteAsync(_fork, participants[2]);
        var fourthTask = fourth.ExecuteAsync(_fork, participants[3]);
        await Task.WhenAll(firstTask, secondTask, thirdTask, fourthTask);
        return (await firstTask, await secondTask, await thirdTask, await fourthTask);
    }

    /// <summary>Runs an arbitrary number of homogeneous child runs concurrently.</summary>
    public async ValueTask<TResult[]> RunAsync<TResult>(
        params InterpreterRun<TResult>[] runs
    )
    {
        ArgumentNullException.ThrowIfNull(runs);
        if(runs.Length == 0)
        {
            return [];
        }

        var participants = _fork.AddChildRuns(_participant, runs);
        var tasks = new Task<TResult>[runs.Length];
        for(int i = 0; i < tasks.Length; i++)
        {
            tasks[i] = runs[i].ExecuteAsync(_fork, participants[i]);
        }

        return await Task.WhenAll(tasks);
    }
}
