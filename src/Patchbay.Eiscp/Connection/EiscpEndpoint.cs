using System.Net;

namespace Patchbay.Eiscp.Connection;

public sealed record EiscpEndpoint(
    IPAddress Address,
    int Port = 60128,
    string? Model = null,
    string? TerminatorOverride = null)
{
    public const int DefaultPort = 60128;

    public EndPoint ToEndPoint() => new IPEndPoint(Address, Port);

    public override string ToString() =>
        Model is not null
            ? $"{Model} @ {Address}:{Port}"
            : $"{Address}:{Port}";
}
