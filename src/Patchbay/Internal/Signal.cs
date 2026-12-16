using Servus.Akka.Transport;

namespace Patchbay.Internal;

/// <summary>What reaches the connection stage from below: a decoded event or a transport lifecycle message.</summary>
internal readonly record struct Signal<TEvent>(TEvent? Event, ITransportInbound? Lifecycle)
{
    public static Signal<TEvent> FromEvent(TEvent evt) => new(evt, null);

    public static Signal<TEvent> FromLifecycle(ITransportInbound message) => new(default, message);
}
