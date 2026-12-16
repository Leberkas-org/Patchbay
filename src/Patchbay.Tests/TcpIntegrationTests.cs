using System.Net;
using System.Net.Sockets;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

public sealed class TcpIntegrationTests : ActorSystemTest
{
    [Fact]
    public async Task Returns_to_connected_after_the_server_is_stopped_and_restarted()
    {
        await using var server = new EchoServer();
        var port = server.Start();
        await using var connection = PatchbayConnection.Open(System, "127.0.0.1", port, LineCodec.Protocol(), FastReconnect());

        await connection.Commands.WriteAsync("before");
        Assert.Equal("before", await connection.Events.ReadAsync().Soon());
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);

        await server.StopAsync();
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting);
        await connection.Commands.WriteAsync("during");
        server.Start(port);
        await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected);

        Assert.Equal("during", await connection.Events.ReadAsync().Soon());
        await connection.Commands.WriteAsync("after");
        Assert.Equal("after", await connection.Events.ReadAsync().Soon());
    }

    /// <summary>A loopback TCP server that echoes every byte back; can be stopped and started on the same port.</summary>
    private sealed class EchoServer : IAsyncDisposable
    {
        private readonly List<TcpClient> _clients = [];
        private TcpListener? _listener;
        private Task _acceptLoop = Task.CompletedTask;

        public int Start(int port = 0)
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listener.Start();
            var listener = _listener;
            _acceptLoop = Task.Run(() => AcceptAsync(listener));
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public async Task StopAsync()
        {
            _listener?.Stop();
            _listener = null;
            await _acceptLoop.ContinueWith(_ => { });
            lock (_clients)
            {
                foreach (var client in _clients)
                {
                    client.Client.LingerState = new LingerOption(true, 0); // reset, not a polite close
                    client.Dispose();
                }

                _clients.Clear();
            }
        }

        public async ValueTask DisposeAsync() => await StopAsync();

        private async Task AcceptAsync(TcpListener listener)
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync();
                lock (_clients)
                {
                    _clients.Add(client);
                }

                _ = EchoAsync(client);
            }
        }

        private static async Task EchoAsync(TcpClient client)
        {
            try
            {
                var stream = client.GetStream();
                var buffer = new byte[1024];
                int read;
                while ((read = await stream.ReadAsync(buffer)) > 0)
                {
                    await stream.WriteAsync(buffer.AsMemory(0, read));
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
            {
                // the server was stopped
            }
        }
    }
}
