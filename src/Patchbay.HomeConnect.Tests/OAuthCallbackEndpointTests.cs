using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Patchbay.HomeConnect.AspNetCore;
using Shouldly;
using Xunit;

namespace Patchbay.HomeConnect.Tests;

public sealed class OAuthCallbackEndpointTests
{
    [Fact]
    public async Task Mapped_callback_hands_code_and_state_to_the_receiver()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        var receiver = app.MapHomeConnectOAuthCallback("/oauth/callback");
        await app.StartAsync();

        // Port 0 binds a free port; after start, Urls holds the bound address
        var address = app.Urls.First();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pending = receiver(new Uri("https://auth.example.com/authorize"), timeout.Token);

        using var http = new HttpClient();
        using var response = await http.GetAsync(
            new Uri($"{address}/oauth/callback?code=the-code&state=the-state"), timeout.Token);

        response.IsSuccessStatusCode.ShouldBeTrue();
        var code = await pending;
        code.Code.ShouldBe("the-code");
        code.State.ShouldBe("the-state");

        await app.StopAsync();
    }
}
