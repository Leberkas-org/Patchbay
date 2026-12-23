using Patchbay.Testing;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

public sealed class PollingTests : ActorSystemTest
{
    private async Task<(FakeDevice Device, PatchbayConnection<string, string> Connection)> ConnectedAsync()
    {
        var device = new FakeDevice();
        device.Accept();
        var connection = device.Open(System, LineCodec.Protocol(), FastReconnect());
        await connection.WaitUntilConnectedAsync().Soon();
        return (device, connection);
    }

    [Fact]
    public async Task Two_polls_on_one_connection_each_get_only_their_own_results()
    {
        var (_, connection) = await ConnectedAsync();
        await using var _ = connection;

        await using var fast = connection.Poll(TimeSpan.FromMilliseconds(20), _ => Task.FromResult("fast"));
        await using var slow = connection.Poll(TimeSpan.FromMilliseconds(60), _ => Task.FromResult("slow"));

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("fast", (await fast.Results.ReadAsync().Soon()).Value);
            Assert.Equal("slow", (await slow.Results.ReadAsync().Soon()).Value);
        }
    }

    [Fact]
    public async Task No_calls_are_made_while_disconnected_and_exactly_one_right_after_reconnecting()
    {
        var (device, connection) = await ConnectedAsync();
        await using var _ = connection;
        var calls = 0;

        await using var poll = connection.Poll(TimeSpan.FromMilliseconds(400), _ => Task.FromResult(Interlocked.Increment(ref calls)));
        await poll.Results.ReadAsync().Soon();

        device.Drop();
        device.Refuse();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting);
        var before = Volatile.Read(ref calls);
        await Task.Delay(1000); // two and a half intervals
        Assert.Equal(before, Volatile.Read(ref calls));

        device.Accept();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);
        await TestExtensions.WaitUntil(() => Volatile.Read(ref calls) == before + 1);
        await Task.Delay(200); // well inside the next interval
        Assert.Equal(before + 1, Volatile.Read(ref calls));
    }

    [Fact]
    public async Task A_poll_started_while_connecting_calls_as_soon_as_the_connection_is_up()
    {
        var device = new FakeDevice();
        await using var connection = device.Open(System, LineCodec.Protocol(), FastReconnect());

        await using var poll = connection.Poll(TimeSpan.FromMinutes(10), _ => Task.FromResult("first"));
        await Task.Delay(100);
        Assert.False(poll.Results.TryRead(out var _));

        device.Accept();
        Assert.Equal("first", (await poll.Results.ReadAsync().Soon()).Value);
    }

    [Fact]
    public async Task A_slow_call_never_overlaps_the_next_one()
    {
        var (_, connection) = await ConnectedAsync();
        await using var _ = connection;
        var running = 0;
        var maxRunning = 0;

        await using var poll = connection.Poll(TimeSpan.FromMilliseconds(20), async ct =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref maxRunning, now);
            await Task.Delay(100, ct);
            Interlocked.Decrement(ref running);
            return now;
        });

        for (var i = 0; i < 4; i++)
        {
            Assert.True((await poll.Results.ReadAsync().Soon()).Succeeded);
        }

        Assert.Equal(1, Volatile.Read(ref maxRunning));
    }

    [Fact]
    public async Task A_failed_call_is_delivered_as_a_failed_result_and_the_poll_goes_on()
    {
        var (_, connection) = await ConnectedAsync();
        await using var _ = connection;
        var calls = 0;

        await using var poll = connection.Poll(TimeSpan.FromMilliseconds(20), _ =>
            Interlocked.Increment(ref calls) == 1
                ? Task.FromException<string>(new TimeoutException("no reply"))
                : Task.FromResult("ok"));

        var failed = await poll.Results.ReadAsync().Soon();
        Assert.False(failed.Succeeded);
        Assert.IsType<TimeoutException>(failed.Error);

        var next = await poll.Results.ReadAsync().Soon();
        Assert.True(next.Succeeded);
        Assert.Equal("ok", next.Value);
    }

    [Fact]
    public async Task Stopping_a_poll_cancels_its_call_completes_its_results_and_leaves_other_polls_running()
    {
        var (_, connection) = await ConnectedAsync();
        await using var _ = connection;
        var cancelled = new TaskCompletionSource();

        var stuck = connection.Poll(TimeSpan.FromMilliseconds(20), async ct =>
        {
            await using var registration = ct.Register(() => cancelled.TrySetResult());
            await Task.Delay(Timeout.Infinite, ct);
            return "never";
        });
        await using var other = connection.Poll(TimeSpan.FromMilliseconds(20), _ => Task.FromResult("other"));
        await other.Results.ReadAsync().Soon();

        await stuck.DisposeAsync().AsTask().Soon();

        await cancelled.Task.Soon();
        Assert.Empty(await stuck.Results.ReadAllToListAsync().Soon());
        Assert.Equal(ConnectionState.Connected, connection.State);
        Assert.Equal("other", (await other.Results.ReadAsync().Soon()).Value);
    }

    [Fact]
    public async Task Disposing_the_connection_stops_its_polls()
    {
        var (_, connection) = await ConnectedAsync();
        await using var poll = connection.Poll(TimeSpan.FromMinutes(10), _ => Task.FromResult("once"));
        await poll.Results.ReadAsync().Soon();

        await connection.DisposeAsync();

        Assert.Empty(await poll.Results.ReadAllToListAsync().Soon());
    }

    [Fact]
    public async Task A_poll_nobody_reads_keeps_running_and_keeps_only_the_newest_results()
    {
        var (_, connection) = await ConnectedAsync();
        await using var _ = connection;
        var calls = 0;

        await using var poll = connection.Poll(
            TimeSpan.FromMilliseconds(10),
            _ => Task.FromResult(Interlocked.Increment(ref calls)),
            new PollOptions { ResultBufferSize = 2 });
        await TestExtensions.WaitUntil(() => Volatile.Read(ref calls) >= 10);

        var first = (await poll.Results.ReadAsync().Soon()).Value;
        var second = (await poll.Results.ReadAsync().Soon()).Value;
        Assert.True(first >= 9, $"expected one of the newest results, got {first}");
        Assert.Equal(first + 1, second);
    }

    [Fact]
    public async Task A_poll_through_a_request_tracker_leaves_other_events_to_the_tracker()
    {
        var (device, connection) = await ConnectedAsync();
        await using var _ = connection;
        static int? KeyOf(string line) => line.IndexOf(':') is > 0 and var colon && int.TryParse(line[..colon], out var key) ? key : null;
        var tracker = new RequestTracker<int, string, string>(connection, r => KeyOf(r)!.Value, KeyOf);

        await using var poll = connection.Poll(TimeSpan.FromMinutes(10), ct => tracker.SendAsync("1:status", cancellationToken: ct));
        Assert.Equal("1:status\n", await device.ReceiveStringAsync().Soon());
        device.Send("pushed\n");
        device.Send("1:on\n");

        Assert.Equal("1:on", (await poll.Results.ReadAsync().Soon()).Value);
        Assert.Equal("pushed", await tracker.Events.ReadAsync().Soon());
    }

    private static void InterlockedMax(ref int target, int value)
    {
        var current = Volatile.Read(ref target);
        while (value > current)
        {
            var seen = Interlocked.CompareExchange(ref target, value, current);
            if (seen == current)
            {
                return;
            }

            current = seen;
        }
    }
}
