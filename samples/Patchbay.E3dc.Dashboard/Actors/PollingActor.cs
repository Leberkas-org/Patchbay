using Akka.Actor;
using Patchbay.E3dc.Dashboard.Configuration;
using Patchbay.E3dc.Messages;
using D = Patchbay.E3dc.Descriptors;

namespace Patchbay.E3dc.Dashboard.Actors;

/// <summary>
/// Runs the polling tiers: the fast poll always, the medium poll only while a browser is connected. The values that
/// rarely change are not polled: they are connect-time reads (see <see cref="StartupReads"/>), re-read after every reconnect.
/// </summary>
public sealed class PollingActor : ReceiveActor
{
    private readonly E3dcOptions _options;
    private readonly IE3dcConnection _connection;
    private readonly IActorRef _gateway;
    private IPoll<RscpDataResponse>? _fast;
    private IPoll<RscpDataResponse>? _medium;
    private int _consumerCount;

    public PollingActor(E3dcOptions options, IE3dcConnection connection, IActorRef gateway)
    {
        _options = options;
        _connection = connection;
        _gateway = gateway;

        Receive<ConsumerConnected>(msg =>
        {
            _consumerCount++;
            if (_consumerCount == 1)
                _medium = Start(TimeSpan.FromSeconds(_options.MediumPollingIntervalSeconds), MediumRequest(_options));
        });

        Receive<ConsumerDisconnected>(msg =>
        {
            _consumerCount = Math.Max(0, _consumerCount - 1);
            if (_consumerCount == 0 && _medium is not null)
            {
                _ = _medium.DisposeAsync().AsTask();
                _medium = null;
            }
        });
    }

    /// <summary>Read after every connect and reconnect; the answers arrive on the connection's events.</summary>
    public static IReadOnlyList<IRscpCommand> StartupReads { get; } =
    [
        RscpRequest.Create().Read(D.Info.SerialNumber, D.Info.ProductionDate, D.Info.SwRelease,
            D.Info.IpAddress, D.Info.SubnetMask, D.Info.Gateway, D.Info.Dns, D.Info.Time, D.Info.TimeZone),
        RscpRequest.Create().Read(D.Ep.IsReadyForSwitch, D.Ep.IsGridConnected, D.Ep.IsIslandGrid),
        RscpRequest.Create().Read(D.Ha.DatapointList, D.Ha.ActuatorStates),
        RscpRequest.Create().Read(D.Um.UpdateStatus)
    ];

    private static RscpRequest FastRequest() => RscpRequest.Create()
        .Read(D.Ems.PowerPv, D.Ems.PowerBat, D.Ems.PowerGrid, D.Ems.PowerHome)
        .Read(D.Ems.BatSoc, D.Ems.Autarky, D.Ems.SelfConsumption);

    private static RscpRequest MediumRequest(E3dcOptions options) => RscpRequest.Create()
        .FromDevice(D.Bat.Device, options.BatDeviceIndex, b => b
            .Read(D.Bat.Rsoc, D.Bat.ModuleVoltage, D.Bat.Current, D.Bat.ChargeCycles))
        .FromDevice(D.Pvi.Device, options.PviDeviceIndex, b => b
            .Read(D.Pvi.AcPower, D.Pvi.AcVoltage, D.Pvi.AcFrequency,
                  D.Pvi.DcPower, D.Pvi.DcVoltage, D.Pvi.DcCurrent))
        .FromDevice(D.Pm.Device, options.PmDeviceIndex, b => b
            .Read(D.Pm.PowerL1, D.Pm.PowerL2, D.Pm.PowerL3,
                  D.Pm.VoltageL1, D.Pm.VoltageL2, D.Pm.VoltageL3,
                  D.Pm.EnergyL1, D.Pm.EnergyL2, D.Pm.EnergyL3))
        .FromDevice(D.Dcdc.Device, options.DcdcDeviceIndex, b => b
            .Read(D.Dcdc.IBat, D.Dcdc.UBat, D.Dcdc.PBat))
        .FromDevice(D.Wb.Device, options.WbDeviceIndex, b => b
            .Read(D.Wb.EnergyAll, D.Wb.EnergySolar, D.Wb.Status, D.Wb.Mode,
                  D.Wb.PmPowerL1, D.Wb.PmPowerL2, D.Wb.PmPowerL3));

    protected override void PreStart() =>
        _fast = Start(TimeSpan.FromSeconds(_options.FastPollingIntervalSeconds), FastRequest());

    protected override void PostStop()
    {
        _ = _fast?.DisposeAsync().AsTask();
        _ = _medium?.DisposeAsync().AsTask();
    }

    /// <summary>Starts a poll and hands every answer to the gateway, which updates the snapshot.</summary>
    private IPoll<RscpDataResponse> Start(TimeSpan interval, RscpRequest request)
    {
        var poll = _connection.Poll(interval, request);
        var gateway = _gateway;
        _ = Task.Run(async () =>
        {
            await foreach (var result in poll.Results.ReadAllAsync())
            {
                if (result.Succeeded)
                    gateway.Tell(new ResponseReceived(result.Value!));
            }
        });
        return poll;
    }

    public static Props Props(E3dcOptions options, IE3dcConnection connection, IActorRef gateway)
        => Akka.Actor.Props.Create(() => new PollingActor(options, connection, gateway));
}
