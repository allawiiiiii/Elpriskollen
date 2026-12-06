using System.Net;
using Elpriskollen.Api.Prices;

namespace Elpriskollen.Tests;

public class ElprisClientTests
{
    internal const string SampleJson = """
        [
          {"SEK_per_kWh":1.73524,"EUR_per_kWh":0.1545,"EXR":11.23,"time_start":"2026-12-05T00:00:00+01:00","time_end":"2026-12-05T00:15:00+01:00"},
          {"SEK_per_kWh":1.71121,"EUR_per_kWh":0.15236,"EXR":11.23,"time_start":"2026-12-05T00:15:00+01:00","time_end":"2026-12-05T00:30:00+01:00"}
        ]
        """;

    [Fact]
    public async Task GetPricesAsync_BuildsCorrectUrl()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, SampleJson);
        var client = CreateClient(handler);

        await client.GetPricesAsync(new DateOnly(2026, 12, 5), PriceArea.SE3);

        Assert.Equal(
            "https://example.test/api/v1/prices/2026/12-05_SE3.json",
            handler.LastRequestUri?.ToString());
    }

    [Fact]
    public async Task GetPricesAsync_ParsesPrices()
    {
        var client = CreateClient(new FakeHandler(HttpStatusCode.OK, SampleJson));

        var prices = await client.GetPricesAsync(new DateOnly(2026, 12, 5), PriceArea.SE3);

        Assert.NotNull(prices);
        Assert.Equal(2, prices.Count);
        Assert.Equal(1.73524m, prices[0].SekPerKwh);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 0, 15, 0, TimeSpan.FromHours(1)), prices[1].TimeStart);
    }

    [Fact]
    public async Task GetPricesAsync_ReturnsNull_WhenPricesNotPublished()
    {
        var client = CreateClient(new FakeHandler(HttpStatusCode.NotFound, ""));

        var prices = await client.GetPricesAsync(new DateOnly(2026, 12, 7), PriceArea.SE3);

        Assert.Null(prices);
    }

    private static ElprisClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") });
}
