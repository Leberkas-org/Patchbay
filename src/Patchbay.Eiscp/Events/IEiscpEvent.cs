namespace Patchbay.Eiscp.Events;

public interface IEiscpEvent
{
    string Code { get; }
    string Parameter { get; }
}
