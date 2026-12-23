using System.Threading.Channels;

namespace Patchbay.Internal;

/// <summary>The state of one connection, shared between its stream and its callers. Thread-safe.</summary>
internal sealed class ConnectionStatus(string endpoint)
{
    private readonly Lock _lock = new();
    private readonly Channel<ConnectionState> _changes = Channel.CreateBounded<ConnectionState>(
        new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest, SingleWriter = true });
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Exception? _error;

    /// <summary>Completes when the state becomes closed.</summary>
    public Task Closed => _closed.Task;

    public string Endpoint { get; } = endpoint;

    public ConnectionState State { get; private set; } = ConnectionState.Connecting;

    public ChannelReader<ConnectionState> Changes => _changes.Reader;

    /// <summary>Moves to <paramref name="state"/>. Nothing changes once the state is closed.</summary>
    public void Set(ConnectionState state, Exception? error = null)
    {
        TaskCompletionSource changed;
        lock (_lock)
        {
            if (State == ConnectionState.Closed || State == state)
            {
                return;
            }

            State = state;
            _error = error;
            _changes.Writer.TryWrite(state);
            if (state == ConnectionState.Closed)
            {
                _changes.Writer.TryComplete();
            }

            changed = _changed;
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        changed.TrySetResult();
        if (state == ConnectionState.Closed)
        {
            _closed.TrySetResult();
        }
    }

    public async Task WaitUntilConnectedAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task changed;
            lock (_lock)
            {
                if (State == ConnectionState.Connected)
                {
                    return;
                }

                if (State == ConnectionState.Closed)
                {
                    throw _error as PatchbayConnectionException
                          ?? new PatchbayConnectionException(Endpoint, "the connection is closed.", _error);
                }

                changed = _changed.Task;
            }

            await changed.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
