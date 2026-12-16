namespace Patchbay.Midea;

public interface IMideaCommand;

public interface IMideaResponse;

public sealed record QueryStateCommand : IMideaCommand;

public sealed record SetStateCommand : IMideaCommand
{
    public bool? PowerOn { get; init; }
    public OperationMode? Mode { get; init; }
    public float? TargetTemperature { get; init; }
    public FanSpeed? FanSpeed { get; init; }
    public SwingMode? SwingMode { get; init; }
    public bool? EcoMode { get; init; }
    public bool? TurboMode { get; init; }
    public bool? SleepMode { get; init; }
}

public sealed record StateResponse(DeviceState State) : IMideaResponse;

internal sealed record TaggedCommand(uint MessageId, IMideaCommand Command);

internal sealed record TaggedResponse(uint MessageId, IMideaResponse Response);
