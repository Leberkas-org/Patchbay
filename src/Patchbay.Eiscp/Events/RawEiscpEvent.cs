namespace Patchbay.Eiscp.Events;

public sealed record RawEiscpEvent(string Code, string Parameter) : IEiscpEvent;
