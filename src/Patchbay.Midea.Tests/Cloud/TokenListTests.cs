using System.Text.Json;
using Patchbay.Midea.Cloud;
using Xunit;

namespace Patchbay.Midea.Tests.Cloud;

public class TokenListTests
{
    private static JsonElement TokenList(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void PicksTheTokenForTheRequestedUdpId()
    {
        var list = TokenList("""
            [
              { "udpId": "aaaa", "token": "0101", "key": "0202" },
              { "udpId": "BBBB", "token": "0303", "key": "0404" }
            ]
            """);

        var token = MSmartHomeClient.FindToken(list, "bbbb");

        Assert.NotNull(token);
        var creds = MSmartHomeClient.ParseCredentials(token.Value);
        Assert.Equal(new byte[] { 3, 3 }, creds.Token);
        Assert.Equal(new byte[] { 4, 4 }, creds.Key);
    }

    [Fact]
    public void ReturnsNullWhenNoTokenMatches()
    {
        var list = TokenList("""[ { "udpId": "aaaa", "token": "0101", "key": "0202" } ]""");

        Assert.Null(MSmartHomeClient.FindToken(list, "cccc"));
    }
}
