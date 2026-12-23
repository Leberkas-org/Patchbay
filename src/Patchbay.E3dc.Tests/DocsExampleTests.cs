using Akka.Actor;
using Akka.Configuration;
using Patchbay.E3dc.Descriptors;
using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Tags;
using Xunit;

namespace Patchbay.E3dc.Tests;

// The usage example of src/Patchbay.E3dc/README.md and docs/e3dc/index.md. Keep them in sync.
public sealed class DocsExampleTests : IAsyncLifetime
{
    private readonly ActorSystem _actorSystem = ActorSystem.Create("docs", ConfigurationFactory.ParseString("akka.loglevel = WARNING"));

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _actorSystem.Terminate();

    [Fact]
    public async Task The_readme_example_works_against_a_simulated_e3dc()
    {
        var device = new SimulatedE3dc();
        device.Accept();
        var actorSystem = _actorSystem;

        await using var e3dc = new E3dcClientFactory(actorSystem).Connect("192.168.1.100", new E3dcConnectionOptions
        {
            User = SimulatedE3dc.User,
            Password = SimulatedE3dc.Password,
            RscpKey = SimulatedE3dc.Key,
            Connection = new ConnectionOptions { Transport = device.Device.Transport }
        });
        await device.AnswerLoginAsync();

        var asking = e3dc.SendAsync(RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerHome, Ems.BatSoc));
        await device.ReceiveFrameAsync();
        device.Send(SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 4200), SimulatedE3dc.Int32(RscpTag.EMS_POWER_HOME, 600));
        var answer = await asking.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(4200, answer.ToEmsPowerSnapshot()!.PvWatts);

        await using var power = e3dc.Poll(TimeSpan.FromSeconds(2), RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerHome));
        await device.ReceiveFrameAsync();
        device.Send(SimulatedE3dc.Int32(RscpTag.EMS_POWER_HOME, 650));
        var result = await power.Results.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(result.Succeeded);
        Assert.Equal(650, result.Value!.ToEmsPowerSnapshot()!.HomeWatts);
    }
}
