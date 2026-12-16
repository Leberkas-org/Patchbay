namespace Patchbay.Eiscp.Connection;

/// <summary>Settings for <see cref="IEiscpClientFactory.Connect(EiscpEndpoint, EiscpConnectionOptions)"/>.</summary>
public sealed record EiscpConnectionOptions
{
    /// <summary>
    /// When <c>true</c>, power, master volume and input are queried after every connect and reconnect, so the events
    /// reader always starts with the receiver's current state. <c>false</c> by default.
    /// </summary>
    public bool QueryStatusOnConnect { get; init; }

    /// <summary>Reconnect, buffer and timeout settings of the underlying Patchbay connection.</summary>
    public ConnectionOptions Connection { get; init; } = new();
}
