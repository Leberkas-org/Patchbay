using Patchbay.Testing;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

/// <summary>Requests are "id:text" lines; replies are "id:text" lines; anything without an id is unsolicited.</summary>
public sealed class RequestTrackerTests : ActorSystemTest
{
    private static int? KeyOf(string line) =>
        line.IndexOf(':') is > 0 and var colon && int.TryParse(line[..colon], out var key) ? key : null;

    private async Task<(FakeDevice Device, PatchbayConnection<string, string> Connection, RequestTracker<int, string, string> Tracker)>
        ConnectedAsync(TimeSpan? defaultTimeout = null)
    {
        var device = new FakeDevice();
        device.Accept();
        var connection = device.Open(System, LineCodec.Protocol(), FastReconnect());
        await connection.WaitUntilConnectedAsync().Soon();
        var tracker = new RequestTracker<int, string, string>(connection, r => KeyOf(r)!.Value, KeyOf, defaultTimeout);
        return (device, connection, tracker);
    }

    [Fact]
    public async Task Out_of_order_replies_complete_their_own_requests()
    {
        var (device, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;

        var first = tracker.SendAsync("1:read");
        var second = tracker.SendAsync("2:read");
        await device.ReceiveStringAsync().Soon();
        await device.ReceiveStringAsync().Soon();
        device.Send("2:two\n");
        device.Send("1:one\n");

        Assert.Equal("1:one", await first.Soon());
        Assert.Equal("2:two", await second.Soon());
        Assert.Equal(0, tracker.PendingCount);
    }

    [Fact]
    public async Task An_unsolicited_event_goes_to_the_events_reader_and_completes_nothing()
    {
        var (device, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;

        var pending = tracker.SendAsync("1:read");
        device.Send("7:pushed by the device\n");
        device.Send("no key at all\n");

        Assert.Equal("7:pushed by the device", await tracker.Events.ReadAsync().Soon());
        Assert.Equal("no key at all", await tracker.Events.ReadAsync().Soon());
        Assert.False(pending.IsCompleted);

        device.Send("1:done\n");
        Assert.Equal("1:done", await pending.Soon());
    }

    [Fact]
    public async Task A_request_without_reply_times_out_naming_the_request_and_a_late_reply_is_unsolicited()
    {
        var (device, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;

        var error = await Assert.ThrowsAsync<TimeoutException>(
            () => tracker.SendAsync("1:slow", TimeSpan.FromMilliseconds(50)).Soon());
        Assert.Contains("1:slow", error.Message);
        Assert.False(tracker.IsPending(1));

        device.Send("1:late\n");
        Assert.Equal("1:late", await tracker.Events.ReadAsync().Soon());
    }

    [Fact]
    public async Task The_default_timeout_applies_when_the_call_sets_none()
    {
        var (_, connection, tracker) = await ConnectedAsync(defaultTimeout: TimeSpan.FromMilliseconds(50));
        await using var __ = connection;

        await Assert.ThrowsAsync<TimeoutException>(() => tracker.SendAsync("1:slow").Soon());
    }

    [Fact]
    public async Task A_cancelled_request_is_removed_and_its_late_reply_is_unsolicited()
    {
        var (device, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;
        using var cts = new CancellationTokenSource();

        var request = tracker.SendAsync("3:read", cancellationToken: cts.Token);
        await device.ReceiveStringAsync().Soon();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.Soon());
        Assert.False(tracker.IsPending(3));
        device.Send("3:late\n");
        Assert.Equal("3:late", await tracker.Events.ReadAsync().Soon());
    }

    [Fact]
    public async Task Pending_requests_fail_with_connection_lost_when_the_connection_drops()
    {
        var (device, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;

        var first = tracker.SendAsync("1:read", TimeSpan.FromMinutes(5));
        var second = tracker.SendAsync("2:read", TimeSpan.FromMinutes(5));
        await device.ReceiveStringAsync().Soon();
        await device.ReceiveStringAsync().Soon();
        device.Drop();
        device.Refuse();

        await Assert.ThrowsAsync<ConnectionLostException>(() => first.Soon());
        await Assert.ThrowsAsync<ConnectionLostException>(() => second.Soon());
        Assert.Equal(0, tracker.PendingCount);
    }

    [Fact]
    public async Task Pending_requests_fail_with_connection_lost_when_the_connection_is_disposed()
    {
        var (device, connection, tracker) = await ConnectedAsync();

        var request = tracker.SendAsync("1:read", TimeSpan.FromMinutes(5));
        await device.ReceiveStringAsync().Soon();
        await connection.DisposeAsync();

        await Assert.ThrowsAsync<ConnectionLostException>(() => request.Soon());
        await tracker.Events.Completion.Soon();
    }

    [Fact]
    public async Task A_key_that_is_already_pending_is_refused()
    {
        var (_, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;

        var first = tracker.SendAsync("1:read", TimeSpan.FromMinutes(5));

        await Assert.ThrowsAsync<InvalidOperationException>(() => tracker.SendAsync("1:again"));
        Assert.False(first.IsCompleted);
    }

    [Fact]
    public async Task Key_sequence_and_tracker_work_together()
    {
        var (device, connection, tracker) = await ConnectedAsync();
        await using var _ = connection;
        var keys = new KeySequence<ushort>(first: 1);

        var a = tracker.SendAsync($"{keys.Next(k => tracker.IsPending(k))}:a");
        var b = tracker.SendAsync($"{keys.Next(k => tracker.IsPending(k))}:b");
        Assert.Equal("1:a\n", await device.ReceiveStringAsync().Soon());
        Assert.Equal("2:b\n", await device.ReceiveStringAsync().Soon());
        device.Send("2:B\n");
        device.Send("1:A\n");

        Assert.Equal("1:A", await a.Soon());
        Assert.Equal("2:B", await b.Soon());
    }
}
