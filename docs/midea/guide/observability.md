# Observability

TurboMidea uses `Microsoft.Extensions.Logging.ILogger` for structured logging and `System.Diagnostics.ActivitySource` for OpenTelemetry traces and metrics.

## Logging

Pass an `ILoggerFactory` to the builder to enable structured log output:

```csharp
using Microsoft.Extensions.Logging;

var loggerFactory = LoggerFactory.Create(builder =>
{
    builder.AddConsole();
    builder.SetMinimumLevel(LogLevel.Debug);
});

using var client = MideaClientBuilder.Create()
    .Host("192.168.1.100")
    .DeviceId(deviceId)
    .Token(token)
    .Key(key)
    .LoggerFactory(loggerFactory)
    .Build(system);
```

If you don't provide a logger factory, all logging is a no-op (no performance impact).

Key log events:
| Level | Message | When |
|-------|---------|------|
| Information | `Connecting to device {DeviceId}` | Initial connect or reconnect |
| Information | `Handshake completed` | TCP key exchange succeeded |
| Debug | `Sending command {CommandType}` | Each command encoded and sent |
| Debug | `Received response {ResponseType}` | Each response decoded |
| Warning | `Connection lost to device {DeviceId}` | TCP disconnected |

## OpenTelemetry Traces

TurboMidea exports traces via `System.Diagnostics.ActivitySource` named `"TurboMidea"`.

Register with your OpenTelemetry SDK:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("TurboMidea")
        .AddConsoleExporter());
```

Spans:
| Span | Description |
|------|-------------|
| `midea.handshake` | 8370 handshake + TCP key derivation |
| `midea.command.send` | Command encoding + transmission |
| `midea.response.parse` | Response decoding + parsing |

## OpenTelemetry Metrics

Metrics via `System.Diagnostics.Metrics.Meter` named `"TurboMidea"`:

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter("TurboMidea")
        .AddConsoleExporter());
```

Instruments:
| Instrument | Type | Description |
|-----------|------|-------------|
| `midea.commands.sent` | Counter | Total commands sent |
| `midea.responses.received` | Counter | Total responses received |
| `midea.handshake.duration` | Histogram (ms) | Handshake duration |
