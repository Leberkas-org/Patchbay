using Akka.Actor;
using Akka.Configuration;
using Servus.Akka.Transport;
using Xunit;

namespace Patchbay.Tests.Support;

/// <summary>A fresh actor system per test.</summary>
public abstract class ActorSystemTest : IAsyncLifetime
{
    // Akka IO retries a refused connect finish-connect-retries times (about 2 s each on Windows), which would make
    // refused connects show up only after the connect timeout.
    private static readonly Config TestConfig = ConfigurationFactory.ParseString("""
        akka.loglevel = WARNING
        akka.io.tcp.finish-connect-retries = 0
        """);

    protected ActorSystem System { get; } = ActorSystem.Create("patchbay-tests", TestConfig);

    /// <summary>Fast, jitter-free reconnects for tests.</summary>
    protected static ConnectionOptions FastReconnect(int? maxAttempts = null, TimeSpan? initialDelay = null) => new()
    {
        Reconnect = new ReconnectOptions
        {
            InitialDelay = initialDelay ?? TimeSpan.FromMilliseconds(10),
            MaxDelay = initialDelay ?? TimeSpan.FromMilliseconds(200),
            Jitter = false,
            MaxAttempts = maxAttempts
        }
    };

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await System.Terminate();
}
