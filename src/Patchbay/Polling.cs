using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

namespace Patchbay;

/// <summary>
/// A running poll, started with <see cref="PollingExtensions.Poll{TCommand,TEvent,T}"/>. Dispose it to stop polling;
/// the connection stays open.
/// </summary>
/// <typeparam name="T">What one call returns.</typeparam>
public interface IPoll<T> : IAsyncDisposable
{
    /// <summary>
    /// The outcome of every call, in order. Completes when the poll is stopped or its connection is closed. When nobody
    /// reads it, the oldest results are dropped, so the poll never holds back the connection.
    /// </summary>
    ChannelReader<PollResult<T>> Results { get; }
}

/// <summary>The outcome of one poll call: a value or the error the call failed with.</summary>
/// <typeparam name="T">What the call returns.</typeparam>
public sealed record PollResult<T>
{
    private PollResult(DateTimeOffset startedAt, T? value, Exception? error)
    {
        StartedAt = startedAt;
        Value = value;
        Error = error;
    }

    /// <summary>When the call started.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>What the call returned; <c>default</c> when it failed.</summary>
    public T? Value { get; }

    /// <summary>What the call failed with; <c>null</c> when it succeeded.</summary>
    public Exception? Error { get; }

    /// <summary>Whether the call returned a value.</summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Error is null;

    /// <summary>A call that returned <paramref name="value"/>.</summary>
    /// <param name="startedAt">When the call started.</param>
    /// <param name="value">What it returned.</param>
    public static PollResult<T> Success(DateTimeOffset startedAt, T value) => new(startedAt, value, null);

    /// <summary>A call that failed with <paramref name="error"/>.</summary>
    /// <param name="startedAt">When the call started.</param>
    /// <param name="error">What it failed with.</param>
    public static PollResult<T> Failure(DateTimeOffset startedAt, Exception error) =>
        new(startedAt, default, error ?? throw new ArgumentNullException(nameof(error)));
}

/// <summary>Settings for <see cref="PollingExtensions.Poll{TCommand,TEvent,T}"/>.</summary>
public sealed record PollOptions
{
    /// <summary>How many results are kept for a reader that falls behind; older ones are dropped. 16 by default.</summary>
    public int ResultBufferSize { get; init; } = 16;

    /// <summary>The clock used for <see cref="PollResult{T}.StartedAt"/> and the interval. <see cref="TimeProvider.System"/> by default.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}

/// <summary>Polling for devices that do not push their state.</summary>
public static class PollingExtensions
{
    /// <summary>
    /// Calls <paramref name="call"/> every <paramref name="interval"/> while <paramref name="connection"/> is connected and
    /// delivers each outcome on the poll's <see cref="IPoll{T}.Results"/>.
    /// </summary>
    /// <remarks>
    /// The first call is made as soon as the connection is connected, and again right after every reconnect. No calls are
    /// made while disconnected, and missed ticks are not made up. A call never overlaps the previous one: a tick that comes
    /// due while a call runs is skipped. A failed call is delivered as a failed result and the poll goes on. The poll only
    /// reads the connection's state, so the connection can also be used by a <see cref="RequestTracker{TKey,TRequest,TEvent}"/>.
    /// </remarks>
    /// <param name="connection">The connection whose state the poll follows.</param>
    /// <param name="interval">Time between the starts of two calls.</param>
    /// <param name="call">The call, for example a request through a <see cref="RequestTracker{TKey,TRequest,TEvent}"/>. Its token is cancelled when the poll stops.</param>
    /// <param name="options">Buffer and clock settings; defaults when <c>null</c>.</param>
    /// <typeparam name="TCommand">The connection's command type.</typeparam>
    /// <typeparam name="TEvent">The connection's event type.</typeparam>
    /// <typeparam name="T">What the call returns.</typeparam>
    /// <returns>The running poll. Dispose it to stop polling.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive, or the buffer size is less than 1.</exception>
    public static IPoll<T> Poll<TCommand, TEvent, T>(
        this IPatchbayConnection<TCommand, TEvent> connection,
        TimeSpan interval,
        Func<CancellationToken, Task<T>> call,
        PollOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(call);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        options ??= new PollOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(options.ResultBufferSize, 1);

        var closed = connection is PatchbayConnection<TCommand, TEvent> patchbay ? patchbay.Closed : null;
        return new RunningPoll<T>(new ConnectionWatch(
            () => connection.State,
            connection.WaitUntilConnectedAsync,
            closed), interval, call, options);
    }

    /// <summary>What a poll needs from its connection.</summary>
    private sealed record ConnectionWatch(
        Func<ConnectionState> State,
        Func<CancellationToken, Task> WaitUntilConnected,
        Task? Closed);

    private sealed class RunningPoll<T> : IPoll<T>
    {
        private readonly ConnectionWatch _connection;
        private readonly TimeSpan _interval;
        private readonly Func<CancellationToken, Task<T>> _call;
        private readonly TimeProvider _time;
        private readonly Channel<PollResult<T>> _results;
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _loop;
        private int _disposed;

        public RunningPoll(ConnectionWatch connection, TimeSpan interval, Func<CancellationToken, Task<T>> call, PollOptions options)
        {
            _connection = connection;
            _interval = interval;
            _call = call;
            _time = options.TimeProvider;
            _results = Channel.CreateBounded<PollResult<T>>(new BoundedChannelOptions(options.ResultBufferSize)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleWriter = true
            });
            _loop = Task.Run(RunAsync);
        }

        public ChannelReader<PollResult<T>> Results => _results.Reader;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                await _stop.CancelAsync().ConfigureAwait(false);
            }

            await _loop.ConfigureAwait(false);
            _stop.Dispose();
        }

        private async Task RunAsync()
        {
            var token = _stop.Token;
            try
            {
                long? due = null; // timestamp of the next tick; null means poll right away
                while (true)
                {
                    if (_connection.State() != ConnectionState.Connected)
                    {
                        // Throws once the connection is closed for good, which ends the poll
                        await _connection.WaitUntilConnected(token).ConfigureAwait(false);
                        due = null; // poll right away after (re)connecting, then on the interval from there
                    }

                    var tick = due ?? _time.GetTimestamp();
                    var started = _time.GetUtcNow();
                    try
                    {
                        var value = await _call(token).ConfigureAwait(false);
                        _results.Writer.TryWrite(PollResult<T>.Success(started, value));
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception error)
                    {
                        _results.Writer.TryWrite(PollResult<T>.Failure(started, error));
                    }

                    var now = _time.GetTimestamp();
                    due = NextTick(tick, now);
                    if (!await WaitAsync(_time.GetElapsedTime(now, due.Value), token).ConfigureAwait(false))
                    {
                        return; // the connection closed while waiting
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (PatchbayConnectionException)
            {
                // The connection closed: the poll ends with it
            }
            finally
            {
                _results.Writer.TryComplete();
            }
        }

        /// <summary>The first tick after <paramref name="now"/>, counting from <paramref name="scheduled"/>, skipping missed ones.</summary>
        private long NextTick(long scheduled, long now)
        {
            var period = (long)(_interval.TotalSeconds * _time.TimestampFrequency);
            if (period <= 0)
            {
                period = 1;
            }

            var next = scheduled + period;
            if (next <= now)
            {
                next += (now - next) / period * period + period;
            }

            return next;
        }

        /// <summary>Waits <paramref name="delay"/>; returns <c>false</c> when the connection closed first.</summary>
        private async Task<bool> WaitAsync(TimeSpan delay, CancellationToken token)
        {
            var timer = Task.Delay(delay, _time, token);
            if (_connection.Closed is null)
            {
                await timer.ConfigureAwait(false);
                return true;
            }

            var first = await Task.WhenAny(timer, _connection.Closed).ConfigureAwait(false);
            if (first == _connection.Closed)
            {
                return false;
            }

            await timer.ConfigureAwait(false); // rethrows cancellation
            return true;
        }
    }
}
