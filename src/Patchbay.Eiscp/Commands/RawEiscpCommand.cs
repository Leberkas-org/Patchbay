namespace Patchbay.Eiscp.Commands;

public sealed record RawEiscpCommand(string Code, string Parameter) : IEiscpCommand;
