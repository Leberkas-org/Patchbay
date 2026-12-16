namespace Patchbay.Midea.Cloud;

public sealed record CloudDevice
{
    public ulong Id { get; init; }
    public string Name { get; init; } = "";
    public string Type { get; init; } = "";
    public string ModelNumber { get; init; } = "";
    public string Sn { get; init; } = "";
    public bool Online { get; init; }
}

public sealed record DeviceCredentials
{
    public byte[] Token { get; init; } = [];
    public byte[] Key { get; init; } = [];
}
