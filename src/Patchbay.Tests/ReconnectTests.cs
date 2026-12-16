using Patchbay.Testing;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

public sealed class ReconnectTests : ActorSystemTest
{
    [Fact]
    public async Task After_a_device_restart_the_connection_returns_and_sends_held_commands_in_order()
    {
        var device = new FakeDevice();
        device.Accept();
        await using var connection = device.Open(System, LineCodec.Protocol(), FastReconnect());
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);

        device.Drop();
        device.Refuse(); // still booting
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting);
        for (var i = 1; i <= 5; i++)
        {
            await connection.Commands.WriteAsync($"cmd{i}");
        }

        device.Accept();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);

        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal($"cmd{i}\n", await device.ReceiveStringAsync().Soon());
        }
    }

    [Fact]
    public async Task Gives_up_after_the_attempt_limit_closes_and_fails_the_events_with_the_endpoint()
    {
        var device = new FakeDevice();
        for (var i = 0; i < 4; i++)
        {
            device.Refuse(); // the first connect plus three reconnect attempts
        }

        await using var connection = device.Open(System, LineCodec.Protocol(), FastReconnect(maxAttempts: 3));

        var error = await Assert.ThrowsAsync<PatchbayConnectionException>(
            () => connection.Events.ReadAllToListAsync().Soon());
        Assert.Contains("fake-device:1", error.Message);
        Assert.Equal("fake-device:1", error.Endpoint);
        Assert.Equal(ConnectionState.Closed, connection.State);
        await Assert.ThrowsAsync<PatchbayConnectionException>(() => connection.WaitUntilConnectedAsync().Soon());

        for (var i = 0; i < 4; i++)
        {
            await device.WaitForConnectAttemptAsync().Soon();
        }
    }

    [Fact]
    public async Task Connect_commands_are_sent_after_every_connect_before_held_caller_commands()
    {
        var device = new FakeDevice();
        device.Accept();
        await using var connection = device.Open(System, LineCodec.Protocol(() => ["STATUS?"]), FastReconnect());

        Assert.Equal("STATUS?\n", await device.ReceiveStringAsync().Soon());
        device.Send("STATUS=on\n");
        Assert.Equal("STATUS=on", await connection.Events.ReadAsync().Soon());
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);

        device.Drop();
        device.Refuse();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting);
        await connection.Commands.WriteAsync("caller");
        device.Accept();

        Assert.Equal("STATUS?\n", await device.ReceiveStringAsync().Soon());
        Assert.Equal("caller\n", await device.ReceiveStringAsync().Soon());
    }

    [Fact]
    public async Task With_the_drop_policy_commands_written_while_disconnected_are_not_sent()
    {
        var device = new FakeDevice();
        device.Accept();
        var options = FastReconnect();
        options = options with { Reconnect = options.Reconnect with { BufferPolicy = Servus.Akka.Transport.ReconnectBufferPolicy.Drop } };
        await using var connection = device.Open(System, LineCodec.Protocol(), options);
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);

        device.Drop();
        device.Refuse();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting);
        await connection.Commands.WriteAsync("lost");
        await TestExtensions.WaitUntil(() => connection.QueuedCommands == 0); // the connection has seen it
        device.Accept();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);
        await connection.Commands.WriteAsync("kept");

        Assert.Equal("kept\n", await device.ReceiveStringAsync().Soon());
    }
}
