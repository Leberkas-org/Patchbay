using System.Threading.Channels;
using Patchbay.Testing;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

public sealed class DisposalTests : ActorSystemTest
{
    [Fact]
    public async Task Disposing_while_waiting_to_reconnect_stops_reconnecting_and_completes_the_events()
    {
        var device = new FakeDevice();
        device.Accept();
        // a long delay before the second attempt: the connection is waiting on its timer when disposed
        var connection = device.Open(System, LineCodec.Protocol(), FastReconnect(initialDelay: TimeSpan.FromMinutes(5)));
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);
        await device.WaitForConnectAttemptAsync().Soon();

        device.Drop();
        device.Refuse(); // the immediate first attempt fails; the next one is minutes away
        await device.WaitForConnectAttemptAsync().Soon();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting);

        await connection.DisposeAsync().AsTask().Soon();

        Assert.Equal(ConnectionState.Closed, connection.State);
        Assert.Empty(await connection.Events.ReadAllToListAsync().Soon()); // completes without error
        Assert.True(connection.Completion.IsCompletedSuccessfully);
        Assert.Contains(ConnectionState.Closed, await connection.StateChanges.ReadAllToListAsync().Soon());
    }

    [Fact]
    public async Task Disposing_a_connected_connection_closes_it_and_completes_the_events()
    {
        var device = new FakeDevice();
        device.Accept();
        var connection = device.Open(System, LineCodec.Protocol());
        await connection.WaitUntilConnectedAsync().Soon();

        await connection.DisposeAsync().AsTask().Soon();

        Assert.Equal(ConnectionState.Closed, connection.State);
        await connection.Events.Completion.Soon();
        Assert.True(connection.Completion.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Writing_after_dispose_fails()
    {
        var device = new FakeDevice();
        device.Accept();
        var connection = device.Open(System, LineCodec.Protocol());
        await connection.DisposeAsync();

        Assert.False(connection.Commands.TryWrite("late"));
        await Assert.ThrowsAsync<ChannelClosedException>(() => connection.Commands.WriteAsync("late").AsTask());
    }

    [Fact]
    public async Task Disposing_twice_is_fine_and_never_connected_connections_dispose_too()
    {
        var device = new FakeDevice(); // never accepts
        var connection = device.Open(System, LineCodec.Protocol());

        await connection.DisposeAsync().AsTask().Soon();
        await connection.DisposeAsync().AsTask().Soon();

        Assert.Equal(ConnectionState.Closed, connection.State);
        Assert.True(connection.Completion.IsCompletedSuccessfully);
        await Assert.ThrowsAsync<PatchbayConnectionException>(() => connection.WaitUntilConnectedAsync().Soon());
    }

    [Fact]
    public async Task Disposed_connections_leave_no_streams_behind()
    {
        var device = new FakeDevice();
        var connections = new List<PatchbayConnection<string, string>>();
        for (var i = 0; i < 10; i++)
        {
            device.Accept();
            var connection = device.Open(System, LineCodec.Protocol());
            await connection.WaitUntilConnectedAsync().Soon();
            connections.Add(connection);
        }

        foreach (var connection in connections)
        {
            await connection.DisposeAsync();
        }

        Assert.All(connections, c => Assert.True(c.Completion.IsCompletedSuccessfully));
        Assert.All(connections, c => Assert.True(c.Events.Completion.IsCompleted));
    }
}
