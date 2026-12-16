using Akka;
using Akka.Streams.Dsl;
using Servus.Akka.Transport;

namespace Patchbay;

/// <summary>
/// How a protocol plugs into a <see cref="PatchbayConnection{TCommand,TEvent}"/>. Create one with
/// <see cref="Protocol.FromCodec{TCommand,TEvent}(Func{BidiFlow{TCommand,Akka.IO.ByteString,Akka.IO.ByteString,TEvent,NotUsed}},Func{IEnumerable{TCommand}}?)"/>
/// or <see cref="Protocol.FromStage{TCommand,TEvent}"/>.
/// </summary>
/// <typeparam name="TCommand">What the caller sends.</typeparam>
/// <typeparam name="TEvent">What the device reports.</typeparam>
public interface IProtocol<TCommand, TEvent>
{
    /// <summary>
    /// Creates the stage between the commands and the transport. It is materialized once per opened connection and
    /// sees every transport message, including connect and disconnect notifications.
    /// </summary>
    BidiFlow<TCommand, ITransportOutbound, ITransportInbound, TEvent, NotUsed> CreateStage();

    /// <summary>Commands sent after every connect and reconnect, before any command held from the caller.</summary>
    IEnumerable<TCommand> ConnectCommands();
}
