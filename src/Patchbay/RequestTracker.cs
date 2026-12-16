using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Patchbay;

/// <summary>
/// Request/response on top of a connection: <see cref="SendAsync"/> writes a request and completes with the first event
/// carrying the same key. Every other event, and every reply that comes too late, is passed on to <see cref="Events"/>.
/// Pending requests fail with <see cref="ConnectionLostException"/> as soon as the connection is lost.
/// </summary>
/// <remarks>
/// The tracker reads the connection's <see cref="IPatchbayConnection{TCommand,TEvent}.Events"/> and
/// <see cref="IPatchbayConnection{TCommand,TEvent}.StateChanges"/>; read both from the tracker instead.
/// </remarks>
/// <typeparam name="TKey">The correlation key, for example a transaction ID.</typeparam>
/// <typeparam name="TRequest">The connection's command type.</typeparam>
/// <typeparam name="TEvent">The connection's event type.</typeparam>
public sealed class RequestTracker<TKey, TRequest, TEvent> where TKey : struct
{
    private readonly IPatchbayConnection<TRequest, TEvent> _connection;
    private readonly Func<TRequest, TKey> _requestKey;
    private readonly Func<TEvent, TKey?> _eventKey;
    private readonly ConcurrentDictionary<TKey, TaskCompletionSource<TEvent>> _pending = new();
    private readonly Channel<TEvent> _events = Channel.CreateBounded<TEvent>(256);
    private readonly Channel<ConnectionState> _states = Channel.CreateBounded<ConnectionState>(
        new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest });

    /// <summary>Starts tracking replies on <paramref name="connection"/>.</summary>
    /// <param name="connection">The connection to send requests on.</param>
    /// <param name="requestKey">Reads the key of a request.</param>
    /// <param name="eventKey">Reads the key of an event; <c>null</c> for events that are not replies.</param>
    /// <param name="defaultTimeout">How long a request waits for its reply unless the call says otherwise; 5 seconds by default.</param>
    public RequestTracker(
        IPatchbayConnection<TRequest, TEvent> connection,
        Func<TRequest, TKey> requestKey,
        Func<TEvent, TKey?> eventKey,
        TimeSpan? defaultTimeout = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _requestKey = requestKey ?? throw new ArgumentNullException(nameof(requestKey));
        _eventKey = eventKey ?? throw new ArgumentNullException(nameof(eventKey));
        DefaultTimeout = defaultTimeout ?? TimeSpan.FromSeconds(5);

        _ = PumpEventsAsync();
        _ = PumpStatesAsync();
    }

    /// <summary>How long a request waits for its reply unless the call says otherwise.</summary>
    public TimeSpan DefaultTimeout { get; }

    /// <summary>Events that answered no pending request, in arrival order. Ends like the connection's events.</summary>
    public ChannelReader<TEvent> Events => _events.Reader;

    /// <summary>The connection's state changes, passed through.</summary>
    public ChannelReader<ConnectionState> StateChanges => _states.Reader;

    /// <summary>How many requests are waiting for a reply.</summary>
    public int PendingCount => _pending.Count;

    /// <summary>Whether a request with <paramref name="key"/> is waiting for a reply. Pass it to <see cref="KeySequence{TKey}.Next"/>.</summary>
    /// <param name="key">The key.</param>
    public bool IsPending(TKey key) => _pending.ContainsKey(key);

    /// <summary>Sends <paramref name="request"/> and waits for the event with the same key.</summary>
    /// <param name="request">The request.</param>
    /// <param name="timeout">How long to wait for the reply; <see cref="DefaultTimeout"/> when <c>null</c>.</param>
    /// <param name="cancellationToken">Cancels the wait; a reply that comes later goes to <see cref="Events"/>.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="TimeoutException">No reply came in time.</exception>
    /// <exception cref="ConnectionLostException">The connection was lost or closed first.</exception>
    /// <exception cref="InvalidOperationException">A request with the same key is already pending.</exception>
    public async Task<TEvent> SendAsync(TRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var key = _requestKey(request);
        var reply = new TaskCompletionSource<TEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_pending.TryAdd(key, reply))
        {
            throw new InvalidOperationException($"A request with key {key} is already pending.");
        }

        var wait = timeout ?? DefaultTimeout;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(wait);
        await using var registration = deadline.Token.Register(() =>
        {
            if (_pending.TryRemove(new KeyValuePair<TKey, TaskCompletionSource<TEvent>>(key, reply)))
            {
                if (cancellationToken.IsCancellationRequested)
                    reply.TrySetCanceled(cancellationToken);
                else
                    reply.TrySetException(new TimeoutException($"No reply to {request} within {wait}."));
            }
        });

        try
        {
            await _connection.Commands.WriteAsync(request, deadline.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _pending.TryRemove(new KeyValuePair<TKey, TaskCompletionSource<TEvent>>(key, reply));
            reply.TrySetException(ex); // no-op when the deadline already ended the request
        }

        return await reply.Task.ConfigureAwait(false);
    }

    private async Task PumpEventsAsync()
    {
        try
        {
            await foreach (var evt in _connection.Events.ReadAllAsync().ConfigureAwait(false))
            {
                if (_eventKey(evt) is { } key && _pending.TryRemove(key, out var reply))
                {
                    reply.TrySetResult(evt);
                }
                else
                {
                    await _events.Writer.WriteAsync(evt).ConfigureAwait(false);
                }
            }

            FailPending(null);
            _events.Writer.TryComplete();
        }
        catch (Exception ex)
        {
            FailPending(ex);
            _events.Writer.TryComplete(ex);
        }
    }

    private async Task PumpStatesAsync()
    {
        await foreach (var state in _connection.StateChanges.ReadAllAsync().ConfigureAwait(false))
        {
            if (state is ConnectionState.Reconnecting or ConnectionState.Closed)
            {
                FailPending(null);
            }

            _states.Writer.TryWrite(state);
        }

        _states.Writer.TryComplete();
    }

    private void FailPending(Exception? cause)
    {
        foreach (var (key, reply) in _pending)
        {
            if (_pending.TryRemove(new KeyValuePair<TKey, TaskCompletionSource<TEvent>>(key, reply)))
            {
                reply.TrySetException(new ConnectionLostException(
                    "The connection was lost before the reply arrived.", cause));
            }
        }
    }
}
