namespace Patchbay.Eiscp.Commands;

public interface IEiscpCommand
{
    string Code { get; }
    string Parameter { get; }
}
