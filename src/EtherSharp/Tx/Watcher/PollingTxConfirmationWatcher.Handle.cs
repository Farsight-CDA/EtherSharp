using EtherSharp.Types;

namespace EtherSharp.Tx.Watcher;

internal sealed partial class PollingTxConfirmationWatcher
{
    private closed record SlotResolution
    {
        public sealed record Included(Bytes32 TransactionHash, ulong BlockNumber, Bytes32 BlockHash) : SlotResolution;
        // Used by a transaction that could not be located.
        public sealed record NonceUsed : SlotResolution;
    }

    private sealed class SlotHashEntry(Bytes32 hash)
    {
        public Bytes32 Hash { get; } = hash;
        public int RefCount { get; set; }
    }

    private sealed class SlotTracker(PollingTxConfirmationWatcher watcher, Address sender, ulong nonce)
    {
        public PollingTxConfirmationWatcher Watcher { get; } = watcher;
        public Address Sender { get; } = sender;
        public ulong Nonce { get; } = nonce;
        public List<TxWatchHandle> Handles { get; } = [];
        public List<SlotHashEntry> Hashes { get; } = [];

        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();
        private Task _runTask = Task.CompletedTask;
        private ulong? _pendingAtBlock;
        private TaskCompletionSource? _checkChanged;
        private ulong _minCheckBlock = UInt64.MaxValue;

        public void Start(Func<CancellationToken, Task> run)
            => _runTask = Task.Run(() => run(_cancellation.Token));

        public Task CancelAsync()
        {
            // Flags the token synchronously but runs its callbacks on the thread pool, so this is safe under the lock.
            _ = _cancellation.CancelAsync();
            return _runTask;
        }

        public void SetPendingBlock(ulong? blockNumber)
        {
            using var scope = Watcher._stateLock.EnterScope();
            _pendingAtBlock = blockNumber;
            if(blockNumber >= _minCheckBlock)
            {
                _checkChanged?.SetResult();
                _checkChanged = null;
                _minCheckBlock = UInt64.MaxValue;
            }
        }

        public async Task<TxInclusionCheckResult> WaitForInclusionCheckAsync(
            Task<TxWatchResult> resolution, ulong minBlockNumber, CancellationToken cancellationToken
        )
        {
            while(true)
            {
                Task changed;
                lock(Watcher._stateLock)
                {
                    if(resolution.IsCompleted)
                    {
                        break;
                    }

                    if(_pendingAtBlock is { } block && block >= minBlockNumber)
                    {
                        return new TxInclusionCheckResult.Pending(block);
                    }

                    // Share one signal across heights and handles. Each waiter rechecks its own outcome on wakeup.
                    _minCheckBlock = Math.Min(_minCheckBlock, minBlockNumber);
                    _checkChanged ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    changed = _checkChanged.Task;
                }

                _ = await Task.WhenAny(changed, resolution).WaitAsync(cancellationToken);
            }

            return new TxInclusionCheckResult.Resolved(await resolution);
        }

        public bool TryAddHash(TxWatchHandle handle, in Bytes32 txHash)
        {
            using var scope = Watcher._stateLock.EnterScope();

            if(Watcher._isDisposed || handle.IsCompleted)
            {
                return false;
            }

            SlotHashEntry? entry = null;
            foreach(var existing in Hashes)
            {
                if(existing.Hash == txHash)
                {
                    entry = existing;
                    break;
                }
            }

            if(entry is null)
            {
                Watcher.ThrowIfTrackedByOtherSlotLocked(in txHash, this);

                entry = new SlotHashEntry(txHash);
                Hashes.Add(entry);
                Watcher._txHashSlots.Add(txHash, this);
            }
            else if(handle.Hashes.Contains(entry))
            {
                return true;
            }

            entry.RefCount++;
            handle.Hashes.Add(entry);
            return true;
        }

        public bool TryRemoveHash(TxWatchHandle handle, in Bytes32 txHash)
        {
            using var scope = Watcher._stateLock.EnterScope();

            if(Watcher._isDisposed || handle.IsCompleted)
            {
                return false;
            }

            foreach(var entry in handle.Hashes)
            {
                if(entry.Hash == txHash)
                {
                    _ = handle.Hashes.Remove(entry);
                    ReleaseHashLocked(entry);
                    return true;
                }
            }

            return false;
        }

        public void Resolve(SlotResolution resolution)
        {
            using var scope = Watcher._stateLock.EnterScope();

            // A slot without handles was abandoned and may already be replaced by a new slot for the same key.
            if(Watcher._isDisposed || Handles.Count == 0)
            {
                return;
            }

            _ = Watcher._slots.Remove((Sender, Nonce));

            foreach(var handle in Handles)
            {
                handle.Complete(resolution switch
                {
                    SlotResolution.Included(var hash, var blockNumber, var blockHash)
                        when handle.TracksHash(in hash)
                        => new TxWatchResult.Confirmed(hash, blockNumber, blockHash),
                    SlotResolution.Included(var hash, var blockNumber, var blockHash)
                        => new TxWatchResult.Replaced(hash, blockNumber, blockHash),
                    SlotResolution.NonceUsed
                        => new TxWatchResult.NonceAlreadyUsed(),
                });
            }

            Handles.Clear();

            foreach(var entry in Hashes)
            {
                _ = Watcher._txHashSlots.Remove(entry.Hash);
            }

            // Stops a search still running when the slot was resolved by NotifyIncluded.
            _ = CancelAsync();
        }

        public void Unregister(TxWatchHandle handle)
        {
            using var scope = Watcher._stateLock.EnterScope();

            if(Watcher._isDisposed || handle.IsCompleted)
            {
                return;
            }

            handle.Abort();

            foreach(var entry in handle.Hashes)
            {
                ReleaseHashLocked(entry);
            }

            _ = Handles.Remove(handle);
            if(Handles.Count > 0)
            {
                return;
            }

            _ = Watcher._slots.Remove((Sender, Nonce));
            _ = CancelAsync();
        }

        private void ReleaseHashLocked(SlotHashEntry entry)
        {
            entry.RefCount--;
            if(entry.RefCount == 0)
            {
                _ = Hashes.Remove(entry);
                _ = Watcher._txHashSlots.Remove(entry.Hash);
            }
        }
    }

    private sealed class TxWatchHandle(SlotTracker slot) : ITxWatch
    {
        private readonly TaskCompletionSource<TxWatchResult> _tcs
            = new TaskCompletionSource<TxWatchResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<SlotHashEntry> Hashes { get; } = [];
        public bool IsCompleted => _tcs.Task.IsCompleted;

        public bool TracksHash(in Bytes32 hash)
        {
            foreach(var entry in Hashes)
            {
                if(entry.Hash == hash)
                {
                    return true;
                }
            }

            return false;
        }

        Address ITxWatch.Sender => slot.Sender;
        ulong ITxWatch.Nonce => slot.Nonce;

        bool ITxWatch.TryAddHash(in Bytes32 txHash)
            => slot.TryAddHash(this, in txHash);

        bool ITxWatch.TryRemoveHash(in Bytes32 txHash)
            => slot.TryRemoveHash(this, in txHash);

        Task<TxInclusionCheckResult> ITxWatch.WaitForInclusionCheckAsync(
            ulong minBlockNumber, CancellationToken cancellationToken
        ) => slot.WaitForInclusionCheckAsync(_tcs.Task, minBlockNumber, cancellationToken);

        Task<TxWatchResult> ITxWatch.WaitAsync(CancellationToken cancellationToken)
            => _tcs.Task.WaitAsync(cancellationToken);

        void IDisposable.Dispose()
            => slot.Unregister(this);

        public void Complete(TxWatchResult result)
            => _tcs.SetResult(result);

        public void Abort()
        {
            _tcs.SetException(new ObjectDisposedException(nameof(ITxWatch)));
            _ = _tcs.Task.Exception;
        }
    }
}
