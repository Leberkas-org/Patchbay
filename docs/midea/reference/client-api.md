# Client API

## `MideaClientBuilder`

Factory for creating `IMideaClient` instances.

```csharp
using var client = MideaClientBuilder.Create()
    .Host("192.168.1.100")
    .Port(6444)                          // optional, default 6444
    .DeviceId(0x1234567890AB)
    .Token(tokenBytes)
    .Key(keyBytes)
    .LoggerFactory(loggerFactory)        // optional
    .Build(actorSystem, commandCapacity: 64);
```

| Method | Description |
|--------|-------------|
| `Create()` | Static factory — returns a new builder instance |
| `Host(string)` | Device IP address or hostname |
| `Port(int)` | TCP port (default: 6444) |
| `DeviceId(ulong)` | Device ID from cloud API |
| `Token(byte[])` | Authentication token from cloud API |
| `Key(byte[])` | Encryption key from cloud API |
| `LoggerFactory(ILoggerFactory)` | Optional structured logging |
| `Build(ActorSystem, int)` | Create the client. Requires an Akka.NET `ActorSystem` |

## `IMideaClient`

The main client interface. Implements `IDisposable`.

```csharp
public interface IMideaClient : IDisposable
{
    ChannelReader<IMideaResponse> Responses { get; }
    bool TrySend(IMideaCommand command);
    ValueTask SendAsync(IMideaCommand command, CancellationToken ct = default);
    Task<IMideaResponse> RequestAsync(IMideaCommand command, CancellationToken ct = default);
}
```

| Member | Description |
|--------|-------------|
| `Responses` | Channel that receives all responses (including unsolicited state updates) |
| `TrySend(command)` | Non-blocking send. Returns `false` if the command buffer is full |
| `SendAsync(command)` | Async send. Waits for buffer space if full |
| `RequestAsync(command)` | Send and wait for the matching response |

## Commands

### `QueryStateCommand`

Queries the current device state. Returns a `StateResponse`.

```csharp
await client.SendAsync(new QueryStateCommand());
```

### `SetStateCommand`

Sets device state. All properties are nullable — only set what you want to change.

```csharp
public sealed record SetStateCommand : IMideaCommand
{
    public bool? PowerOn { get; init; }
    public OperationMode? Mode { get; init; }
    public float? TargetTemperature { get; init; }   // 16.0 – 31.0, 0.5 steps
    public FanSpeed? FanSpeed { get; init; }
    public SwingMode? SwingMode { get; init; }
    public bool? EcoMode { get; init; }
    public bool? TurboMode { get; init; }
    public bool? SleepMode { get; init; }
}
```

## Responses

### `StateResponse`

Contains the current `DeviceState`. See [Device State](/midea/reference/device-state).

```csharp
public sealed record StateResponse(DeviceState State) : IMideaResponse;
```

## Exceptions

### `MideaException`

Thrown for protocol-level errors (handshake failure, cloud API errors, etc.).

```csharp
public sealed class MideaException : Exception;
```
