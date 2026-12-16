using System.Net;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Connection;
using Patchbay.Eiscp.Events;
using Xunit;

namespace Patchbay.Eiscp.Tests.Connection;

/// <summary>Keeps the usage example of the package README compiling. The method is never run.</summary>
public sealed class ReadmeExampleTests
{
    [Fact]
    public void The_readme_examples_compile()
    {
        Assert.NotNull((Func<IEiscpClientFactory, Task>)ReadmeExample);
        Assert.NotNull((Func<IEiscpClientFactory, EiscpEndpoint, Task>)ReadmeStateExample);
    }

    private static async Task ReadmeExample(IEiscpClientFactory factory)
    {
        var receivers = await factory.DiscoverAsync(TimeSpan.FromSeconds(3));
        var endpoint = receivers.FirstOrDefault()
            ?? new EiscpEndpoint(IPAddress.Parse("192.168.1.50"));

        await using var receiver = factory.Connect(endpoint);

        await receiver.Commands.WriteAsync(new SetSystemPower(SystemPower.On));
        await receiver.Commands.WriteAsync(new SetInputSelector(InputSelector.Dvd));
        await receiver.Commands.WriteAsync(new SetMasterVolume(30));

        await receiver.Commands.WriteAsync(new MasterVolumeQuery());      // ask for current state

        await foreach (var evt in receiver.Events.ReadAllAsync())
        {
            switch (evt)
            {
                case SystemPowerChanged power:
                    Console.WriteLine($"Power: {power.Value}");
                    break;

                case MasterVolumeChanged volume:
                    Console.WriteLine($"Volume: {volume.Level}");
                    break;

                case RawEiscpEvent raw:
                    Console.WriteLine($"Unmapped: {raw.Code}{raw.Parameter}");
                    break;
            }
        }

        await receiver.Commands.WriteAsync(new RawEiscpCommand("PWR", "QSTN"));
    }

    private static async Task ReadmeStateExample(IEiscpClientFactory factory, EiscpEndpoint endpoint)
    {
        {
            await using var receiver = factory.Connect(endpoint);
            await receiver.WaitUntilConnectedAsync();
            Console.WriteLine(receiver.State);   // Connecting, Connected, Reconnecting or Closed

            await foreach (var state in receiver.StateChanges.ReadAllAsync())
                Console.WriteLine($"Receiver is {state}");
        }
        {
            await using var receiver = factory.Connect(endpoint, new EiscpConnectionOptions
            {
                QueryStatusOnConnect = true,
                Connection = new ConnectionOptions { Reconnect = ConnectionOptions.DefaultReconnect with { MaxAttempts = 5 } }
            });
        }
    }
}
