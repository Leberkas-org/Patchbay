namespace Patchbay.Modbus.Explorer;

using Akka.Actor;

/// <summary>
/// Holds the one device connection the explorer works with. Connecting again
/// replaces the previous connection.
/// </summary>
public sealed class ExplorerSession(ActorSystem system) : IDisposable
{
    private readonly Lock _gate = new();
    private ModbusClient? _client;

    public ModbusClientOptions? Options { get; private set; }

    public bool IsConnected
    {
        get { lock (_gate) return _client?.IsConnected == true; }
    }

    /// <summary>
    /// Connects and reads register 0 once to check that the device answers.
    /// An error response from the device counts as an answer.
    /// </summary>
    public async Task ConnectAsync(ModbusClientOptions options)
    {
        var client = new ModbusClient(system, options);
        lock (_gate)
        {
            _client?.Dispose();
            _client = client;
            Options = options;
        }

        client.Connect();
        try
        {
            await client.ReadAsync(0, 1);
        }
        catch (ModbusException)
        {
            // The device answered, it just has no register 0
        }
        catch (Exception ex)
        {
            Disconnect();
            throw new InvalidOperationException($"No answer from {options.Host}:{options.Port}", ex);
        }
    }

    public void Disconnect()
    {
        lock (_gate)
        {
            _client?.Dispose();
            _client = null;
            Options = null;
        }
    }

    /// <summary>
    /// Reads every address in the range. Each address is read together with the next one,
    /// so 32-bit values can be shown. Addresses the device rejects are left out.
    /// </summary>
    public async Task<List<ScannedRegister>> ScanAsync(ushort start, ushort end, bool inputRegisters)
    {
        var client = Current();
        var found = new List<ScannedRegister>();

        for (var address = start; address <= end; address++)
        {
            ushort[] raw;
            try
            {
                raw = await client.ReadAsync(address, 2, inputRegisters);
            }
            catch (ModbusException)
            {
                // The next address may not exist. Try this one on its own.
                try { raw = await client.ReadAsync(address, 1, inputRegisters); }
                catch (ModbusException) { continue; }
            }

            found.Add(ScannedRegister.From(address, raw[0], raw.Length > 1 ? raw[1] : null));
            if (address == ushort.MaxValue) break;
        }

        return found;
    }

    public Task WriteAsync(ushort address, ushort value) => Current().WriteAsync(address, value);

    private ModbusClient Current()
    {
        lock (_gate)
        {
            return _client is { IsConnected: true } client
                ? client
                : throw new InvalidOperationException("Not connected to a device");
        }
    }

    public void Dispose() => Disconnect();
}

/// <summary>
/// One register as the explorer shows it: the raw words plus common interpretations.
/// The 32-bit values combine this register with the next one, in both word orders.
/// </summary>
public sealed record ScannedRegister(
    ushort Address,
    ushort Raw0,
    ushort? Raw1,
    short Int16,
    int? Int32,
    float? Float,
    float? FloatSwapped)
{
    public string Hex => $"0x{Address:X4}";

    public static ScannedRegister From(ushort address, ushort raw0, ushort? raw1)
    {
        if (raw1 is not { } next)
            return new(address, raw0, null, (short)raw0, null, null, null);

        var bigEndian = ((uint)raw0 << 16) | next;
        var swapped = ((uint)next << 16) | raw0;

        return new(address, raw0, next, (short)raw0, (int)bigEndian, Finite(bigEndian), Finite(swapped));
    }

    private static float? Finite(uint bits)
    {
        var value = BitConverter.UInt32BitsToSingle(bits);
        return float.IsFinite(value) ? value : null;
    }
}
