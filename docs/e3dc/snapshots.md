# Typed snapshots

Answers are lists of RSCP items. For the common values, extension methods on `RscpDataResponse` turn them into records. They live in the `Patchbay.E3dc` namespace.

```csharp
var answer = await e3dc.SendAsync(RscpRequest.Create()
    .Read(Ems.PowerPv, Ems.PowerBat, Ems.PowerGrid, Ems.PowerHome, Ems.BatSoc)
    .FromDevice(Bat.Device, 0, b => b.Read(Bat.All)));

var ems = answer.ToEmsPowerSnapshot();   // null if the answer has no EMS values
var bat = answer.ToBatterySnapshot();    // null if the answer has no battery values
```

The other conversions are `ToInverterSnapshot`, `ToPowerMeterSnapshot`, `ToDcdcSnapshot`, `ToEmergencyPowerSnapshot`, `ToWallboxSnapshot` and `ToDeviceInfo`. Each returns `null` when the answer holds none of its tags. Fields you did not request are `0`, `false` or empty.

## The records

## EmsPowerSnapshot

```csharp
public sealed record EmsPowerSnapshot(
    int PvWatts,           // Solar generation
    int BatteryWatts,      // Battery power (positive = charging)
    int GridWatts,         // Grid power (positive = import, negative = feed-in)
    int HomeWatts,         // Home consumption
    int AdditionalWatts,   // Additional sources
    float Soc,             // State of charge (0-100%)
    float Autarky,         // Autarky rate (%)
    float SelfConsumption  // Self-consumption rate (%)
);
```

## BatterySnapshot

```csharp
public sealed record BatterySnapshot(
    float Rsoc,        // Relative state of charge (%)
    float Voltage,     // Module voltage (V)
    float Current,     // Current (A)
    int ChargeCycles,  // Number of cycles
    int StatusCode,    // Battery status
    int ErrorCode      // Error code (0 = no error)
);
```

## InverterSnapshot

```csharp
public sealed record InverterSnapshot(
    float AcPowerL1, float AcPowerL2, float AcPowerL3,       // AC power per phase (W)
    float AcVoltageL1, float AcVoltageL2, float AcVoltageL3, // AC voltage per phase (V)
    float DcPower, float DcVoltage, float DcCurrent,          // DC side
    float Frequency                                            // Grid frequency (Hz)
);
```

## PowerMeterSnapshot

```csharp
public sealed record PowerMeterSnapshot(
    float PowerL1, float PowerL2, float PowerL3,       // Power per phase (W)
    float VoltageL1, float VoltageL2, float VoltageL3, // Voltage per phase (V)
    double EnergyL1, double EnergyL2, double EnergyL3  // Cumulative energy (Wh)
);
```

## DcdcSnapshot

```csharp
public sealed record DcdcSnapshot(
    float BatteryCurrent,  // DC-DC converter battery current (A)
    float BatteryVoltage,  // DC-DC converter battery voltage (V)
    float BatteryPower     // DC-DC converter battery power (W)
);
```

## EmergencyPowerSnapshot

```csharp
public sealed record EmergencyPowerSnapshot(
    bool IsReadyForSwitch,  // Can switch to island mode
    bool IsGridConnected,   // Connected to utility grid
    bool IsIslandGrid       // Running in island mode
);
```

## WallboxSnapshot

```csharp
public sealed record WallboxSnapshot(
    double EnergyAll, double EnergySolar,                  // Total / solar energy (Wh)
    int Status, int ErrorCode, int Mode,                   // Status codes
    float PowerL1, float PowerL2, float PowerL3            // Charging power per phase (W)
);
```

## DeviceInfo

```csharp
public sealed record DeviceInfo(
    string SerialNumber, string ProductionDate, string SwRelease,
    string IpAddress, string SubnetMask, string Gateway
);
```
