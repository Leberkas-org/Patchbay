using System.Net;
using Patchbay.Eiscp.Connection;

namespace Patchbay.Eiscp.WebRemote;

public sealed class ReceiverAutoConnectService : BackgroundService
{
    private readonly ReceiverStateService _receiver;
    private readonly IEiscpClientFactory _factory;
    private readonly IConfiguration _config;
    private readonly ILogger<ReceiverAutoConnectService> _logger;

    public ReceiverAutoConnectService(
        ReceiverStateService receiver,
        IEiscpClientFactory factory,
        IConfiguration config,
        ILogger<ReceiverAutoConnectService> logger)
    {
        _receiver = receiver;
        _factory = factory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_config.GetValue<bool>("Receiver:AutoConnect"))
            return;

        var host = _config.GetValue<string>("Receiver:Host");

        if (!string.IsNullOrEmpty(host) && IPAddress.TryParse(host, out var ip))
        {
            _logger.LogInformation("Connecting to configured receiver at {Host}", host);
            _receiver.Connect(new EiscpEndpoint(ip));
            return;
        }

        _logger.LogInformation("No receiver configured, running discovery...");
        try
        {
            var endpoints = await _factory.DiscoverAsync(TimeSpan.FromSeconds(5), ct);
            if (endpoints.Count > 0)
            {
                var ep = endpoints[0];
                _logger.LogInformation("Discovered {Model} at {Address}:{Port}, connecting",
                    ep.Model, ep.Address, ep.Port);
                _receiver.Connect(ep);
            }
            else
            {
                _logger.LogWarning("No receivers found on the network");
            }
        }
        catch (OperationCanceledException) { }
    }
}
