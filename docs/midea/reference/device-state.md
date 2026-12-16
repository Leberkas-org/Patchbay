# Device State

## `DeviceState`

Represents the current state of a Midea AC unit, returned inside `StateResponse`.

```csharp
public sealed record DeviceState
{
    public bool PowerOn { get; init; }
    public OperationMode Mode { get; init; }
    public float TargetTemperature { get; init; }
    public FanSpeed FanSpeed { get; init; }
    public SwingMode SwingMode { get; init; }
    public bool EcoMode { get; init; }
    public bool TurboMode { get; init; }
    public bool SleepMode { get; init; }
    public float IndoorTemperature { get; init; }
    public float OutdoorTemperature { get; init; }
    public byte IndoorHumidity { get; init; }
}
```

## `OperationMode`

```csharp
public enum OperationMode : byte
{
    Auto = 1,
    Cool = 2,
    Dry  = 3,
    Heat = 4,
    Fan  = 5
}
```

## `FanSpeed`

```csharp
public enum FanSpeed : byte
{
    Auto   = 102,
    Silent = 20,
    Low    = 40,
    Medium = 60,
    High   = 80,
    Full   = 100
}
```

::: info Raw Values
Some Midea devices may report fan speed values not in this enum. The raw byte value is always preserved — cast to `(byte)state.FanSpeed` to see it.
:::

## `SwingMode`

```csharp
public enum SwingMode : byte
{
    Off        = 0x00,
    Vertical   = 0x0C,
    Horizontal = 0x03,
    Both       = 0x0F
}
```
