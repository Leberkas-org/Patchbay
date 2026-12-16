using System.Text;
using Akka;
using Akka.IO;
using Akka.Streams.Dsl;

namespace Patchbay.Tests.Support;

/// <summary>Commands and events are text lines ending in '\n'.</summary>
public static class LineCodec
{
    public static BidiFlow<string, ByteString, ByteString, string, NotUsed> Create() =>
        BidiFlow.FromFlows(
            Flow.Create<string>().Select(line => ByteString.FromString(line + "\n", Encoding.UTF8)),
            Framing.Delimiter(ByteString.FromString("\n"), maximumFrameLength: 1024)
                .Select(frame => frame.ToString(Encoding.UTF8)));

    public static IProtocol<string, string> Protocol(Func<IEnumerable<string>>? connectCommands = null) =>
        Patchbay.Protocol.FromCodec(Create, connectCommands);
}
