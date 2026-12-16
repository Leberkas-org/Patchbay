<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../../branding/logo-dark.svg">
    <img src="../../branding/logo.svg" alt="Patchbay" width="420">
  </picture>
</p>

# Patchbay

The shared base of the **Patchbay** family of [Akka.Streams](https://getakka.net/articles/streams/introduction.html) protocol clients. It turns a protocol codec into a ready-to-use device connection:

- **Channel API**: write commands to a `ChannelWriter`, read events from a `ChannelReader`.
- **Connection state**: `Connecting`, `Connected`, `Reconnecting`, `Closed`, readable, observable and awaitable.
- **Automatic reconnect** with exponential backoff; commands written while disconnected are sent after reconnecting.
- **Connect commands**: status queries a protocol sends after every (re)connect.
- **Request/response**: `RequestTracker` matches replies to requests by key, with timeouts.
- **Testable without a device**: `ConnectionOptions.Transport` takes an in-memory transport, so protocol tests need no sockets.

You only need this package directly when you write a protocol client. Users of `Patchbay.Eiscp` and the other libraries get it as a dependency.

## Installation

```shell
dotnet add package Patchbay
```

## A protocol in a few lines

```csharp
using System.Text;
using Akka.IO;
using Akka.Streams.Dsl;
using Patchbay;

// Commands and events are text lines
var protocol = Protocol.FromCodec(() => BidiFlow.FromFlows(
    Flow.Create<string>().Select(line => ByteString.FromString(line + "\n")),
    Framing.Delimiter(ByteString.FromString("\n"), maximumFrameLength: 1024)
        .Select(frame => frame.ToString(Encoding.UTF8))));

await using var device = PatchbayConnection.Open(actorSystem, "192.168.1.50", 4000, protocol);

await device.Commands.WriteAsync("POWER ON");

await foreach (var line in device.Events.ReadAllAsync())
{
    Console.WriteLine(line);
}
```

`Open` returns at once and connects in the background. When the connection drops, it reconnects on its own; `ConnectionOptions` sets delays, an attempt limit and whether commands written meanwhile are held or dropped.

On Windows, Akka IO retries a refused connect `akka.io.tcp.finish-connect-retries` times (5, about 2 s each), so a device that refuses connections is noticed only after the connect timeout. Set it to `0` in your HOCON to notice refusals at once.

Full documentation: [leberkas-org.github.io/Patchbay](https://leberkas-org.github.io/Patchbay/guide/connections).

## License

Apache-2.0
