namespace Patchbay;

/// <summary>Where a <see cref="IPatchbayConnection{TCommand,TEvent}"/> stands.</summary>
public enum ConnectionState
{
    /// <summary>Opened, but no connection to the device was made yet.</summary>
    Connecting,

    /// <summary>Connected to the device; commands are sent right away.</summary>
    Connected,

    /// <summary>The connection was lost and is being re-established; commands are held or dropped per <see cref="Servus.Akka.Transport.ReconnectOptions.BufferPolicy"/>.</summary>
    Reconnecting,

    /// <summary>Disposed, or reconnecting gave up. A closed connection never opens again.</summary>
    Closed
}
