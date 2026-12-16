using Akka;
using Akka.IO;
using Akka.Streams.Dsl;
using Patchbay.Internal;
using Servus.Akka.Transport;

namespace Patchbay;

/// <summary>Creates <see cref="IProtocol{TCommand,TEvent}"/> instances.</summary>
public static class Protocol
{
    /// <summary>
    /// A protocol made of a byte codec: commands to bytes and bytes to events, with framing. A fresh codec is created by
    /// <paramref name="codec"/> for every connection, so framing state never leaks from one connection to the next.
    /// Connect and disconnect notifications are kept away from the codec.
    /// </summary>
    /// <param name="codec">Creates the codec for one connection: the top side takes commands and emits events.</param>
    /// <param name="connectCommands">Commands to send after every connect and reconnect; evaluated each time.</param>
    public static IProtocol<TCommand, TEvent> FromCodec<TCommand, TEvent>(
        Func<BidiFlow<TCommand, ByteString, ByteString, TEvent, NotUsed>> codec,
        Func<IEnumerable<TCommand>>? connectCommands = null)
    {
        ArgumentNullException.ThrowIfNull(codec);
        return new DelegateProtocol<TCommand, TEvent>(
            () => BidiFlow.FromGraph(new CodecStage<TCommand, TEvent>(codec)), connectCommands);
    }

    /// <summary>
    /// A protocol made of a byte codec blueprint. The blueprint is materialized again for every connection; state
    /// captured outside the materialization (a variable closed over by a <c>Select</c>) is shared, so prefer the overload
    /// taking a factory when the codec keeps state.
    /// </summary>
    /// <param name="codec">The codec: the top side takes commands and emits events.</param>
    /// <param name="connectCommands">Commands to send after every connect and reconnect; evaluated each time.</param>
    public static IProtocol<TCommand, TEvent> FromCodec<TCommand, TEvent>(
        BidiFlow<TCommand, ByteString, ByteString, TEvent, NotUsed> codec,
        Func<IEnumerable<TCommand>>? connectCommands = null)
    {
        ArgumentNullException.ThrowIfNull(codec);
        return FromCodec(() => codec, connectCommands);
    }

    /// <summary>
    /// A lifecycle-aware protocol. The stage sees every transport message, including <see cref="TransportConnected"/>
    /// and <see cref="TransportDisconnected"/>, so it can run a handshake after each connect and hold commands until it
    /// is done. It is materialized once per opened connection and keeps its state across reconnects.
    /// </summary>
    /// <param name="stage">The stage: the top side takes commands and emits events, the bottom side talks to the transport.</param>
    /// <param name="connectCommands">Commands to send after every connect and reconnect; evaluated each time.</param>
    public static IProtocol<TCommand, TEvent> FromStage<TCommand, TEvent>(
        BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent, NotUsed> stage,
        Func<IEnumerable<TCommand>>? connectCommands = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return new DelegateProtocol<TCommand, TEvent>(() => stage, connectCommands);
    }

    private sealed class DelegateProtocol<TCommand, TEvent>(
        Func<BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent, NotUsed>> createStage,
        Func<IEnumerable<TCommand>>? connectCommands) : IProtocol<TCommand, TEvent>
    {
        public BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent, NotUsed> CreateStage() => createStage();

        public IEnumerable<TCommand> ConnectCommands() => connectCommands?.Invoke() ?? [];
    }
}
