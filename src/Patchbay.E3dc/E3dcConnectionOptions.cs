using Patchbay.E3dc.Messages;

namespace Patchbay.E3dc;

/// <summary>Settings for <see cref="E3dcClientFactory.Connect"/>.</summary>
public sealed record E3dcConnectionOptions
{
    /// <summary>The RSCP user, as set up on the E3DC (usually the E3DC portal login).</summary>
    public string User { get; init; } = "";

    /// <summary>The RSCP password.</summary>
    public string Password { get; init; } = "";

    /// <summary>The RSCP key set on the device under Personalize, RSCP. Frames are encrypted with it.</summary>
    public string RscpKey { get; init; } = "";

    /// <summary>
    /// Requests sent after every connect and reconnect, once logged in: values that rarely change, such as device info.
    /// Their answers arrive on <see cref="IE3dcConnection.Events"/>.
    /// </summary>
    public IReadOnlyList<IRscpCommand> ConnectReads { get; init; } = [];

    /// <summary>How long <see cref="IE3dcConnection.SendAsync"/> waits for an answer unless the call says otherwise. 5 seconds by default.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// When the device does not answer a frame within this time, the next request is sent and the late answer is discarded
    /// when it comes. 15 seconds by default.
    /// </summary>
    public TimeSpan ReplyTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Reconnect, buffer and transport settings of the underlying connection.</summary>
    public ConnectionOptions Connection { get; init; } = new();
}
