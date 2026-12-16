namespace Patchbay.Midea.Sample.Services;

using Akka.Actor;
using Microsoft.Extensions.Logging;

public sealed record ProtocolLogEntry(DateTime Timestamp, string Direction, string Summary);

public sealed class DeviceService : IDisposable
{
    private const int MaxLogEntries = 80;

    private readonly ILogger<DeviceService> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly List<ProtocolLogEntry> _log = new();
    private ActorSystem? _system;
    private IMideaClient? _client;

    public DeviceState? CurrentState { get; private set; }
    public bool IsConnected => _client != null;
    public string? ConnectedHost { get; private set; }
    public string? Error { get; private set; }
    public IReadOnlyList<ProtocolLogEntry> Log => _log;

    public event Func<Task>? OnStateChanged;
    public event Func<Task>? OnConnectionChanged;
    public event Func<Task>? OnLogChanged;

    public DeviceService(ILogger<DeviceService> logger, ILoggerFactory loggerFactory)
    {
        _logger = logger;
        _loggerFactory = loggerFactory;
    }

    public void Connect(string host, ulong deviceId, byte[] token, byte[] key)
    {
        Disconnect();
        Error = null;

        try
        {
            _logger.LogInformation("Connecting to {Host}, deviceId={DeviceId}", host, deviceId);
            _system = ActorSystem.Create("midea");
            _client = MideaClientBuilder.Create()
                .Host(host)
                .DeviceId(deviceId)
                .Token(token)
                .Key(key)
                .LoggerFactory(_loggerFactory)
                .Build(_system);

            ConnectedHost = host;
            _logger.LogInformation("Client built, listening for updates");
            _ = Task.Run(ListenForUpdates);
            OnConnectionChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Disconnect();
        }
    }

    public void Disconnect()
    {
        _client?.Dispose();
        _client = null;
        _system?.Dispose();
        _system = null;
        CurrentState = null;
        ConnectedHost = null;
        OnConnectionChanged?.Invoke();
    }

    public async Task QueryStateAsync()
    {
        if (_client == null) return;

        try
        {
            Error = null;
            AddLog("SEND", "QueryState");
            await _client.SendAsync(new QueryStateCommand());
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            AddLog("ERR", ex.Message);
        }
    }

    public async Task SetStateAsync(SetStateCommand cmd)
    {
        if (_client == null) return;

        try
        {
            Error = null;
            var merged = new SetStateCommand
            {
                PowerOn = cmd.PowerOn ?? CurrentState?.PowerOn ?? false,
                Mode = cmd.Mode ?? CurrentState?.Mode ?? OperationMode.Auto,
                TargetTemperature = cmd.TargetTemperature ?? CurrentState?.TargetTemperature ?? 24,
                FanSpeed = cmd.FanSpeed ?? CurrentState?.FanSpeed ?? FanSpeed.Auto,
                SwingMode = cmd.SwingMode ?? CurrentState?.SwingMode ?? SwingMode.Off,
                EcoMode = cmd.EcoMode ?? CurrentState?.EcoMode ?? false,
                TurboMode = cmd.TurboMode ?? CurrentState?.TurboMode ?? false,
                SleepMode = cmd.SleepMode ?? CurrentState?.SleepMode ?? false,
            };
            AddLog("SEND", FormatSetCommand(merged));
            await _client.SendAsync(merged);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            AddLog("ERR", ex.Message);
        }
    }

    private async Task ListenForUpdates()
    {
        if (_client == null) return;

        try
        {
            _logger.LogInformation("Listening for responses");
            await foreach (var msg in _client.Responses.ReadAllAsync())
            {
                _logger.LogDebug("Got response: {ResponseType}", msg.GetType().Name);
                if (msg is StateResponse sr)
                {
                    CurrentState = sr.State;
                    AddLog("RECV", FormatState(sr.State));
                    if (OnStateChanged != null)
                        await OnStateChanged.Invoke();
                }
                else
                {
                    AddLog("RECV", msg.GetType().Name);
                }
            }
            _logger.LogInformation("Response channel completed");
            AddLog("INFO", "Connection closed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Listen error");
            Error = ex.Message;
            AddLog("ERR", ex.Message);
        }
    }

    private void AddLog(string direction, string summary)
    {
        _log.Add(new ProtocolLogEntry(DateTime.Now, direction, summary));
        if (_log.Count > MaxLogEntries)
            _log.RemoveAt(0);
        OnLogChanged?.Invoke();
    }

    private static string FormatSetCommand(SetStateCommand cmd)
    {
        var parts = new List<string>();
        if (cmd.PowerOn != null) parts.Add($"Power={cmd.PowerOn}");
        if (cmd.Mode != null) parts.Add($"Mode={cmd.Mode}");
        if (cmd.TargetTemperature != null) parts.Add($"Temp={cmd.TargetTemperature:0.#}");
        if (cmd.FanSpeed != null) parts.Add($"Fan={cmd.FanSpeed}({(byte)cmd.FanSpeed})");
        if (cmd.SwingMode != null) parts.Add($"Swing={cmd.SwingMode}");
        if (cmd.EcoMode != null) parts.Add($"Eco={cmd.EcoMode}");
        if (cmd.TurboMode != null) parts.Add($"Turbo={cmd.TurboMode}");
        if (cmd.SleepMode != null) parts.Add($"Sleep={cmd.SleepMode}");
        return $"SetState [{string.Join(", ", parts)}]";
    }

    private static string FormatState(DeviceState s) =>
        $"Power={s.PowerOn}, {s.Mode}, {s.TargetTemperature:0.#}°C, Fan={s.FanSpeed}({(byte)s.FanSpeed}), " +
        $"Swing={s.SwingMode}, Indoor={s.IndoorTemperature:0.#}°C, Outdoor={s.OutdoorTemperature:0.#}°C, " +
        $"Humidity={s.IndoorHumidity}%, Eco={s.EcoMode}, Turbo={s.TurboMode}, Sleep={s.SleepMode}";

    public void Dispose() => Disconnect();
}
