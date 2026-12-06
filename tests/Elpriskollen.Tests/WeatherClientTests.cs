using System.Globalization;
using System.Net;
using Elpriskollen.Api.Weather;

namespace Elpriskollen.Tests;

public class WeatherClientTests
{
    // Två UTC-dygn, så som Open-Meteo svarar när vi ber om start_date/end_date.
    private const string SampleJson = """
        {
          "hourly": {
            "time": ["2026-12-04T22:00", "2026-12-04T23:00", "2026-12-05T00:00", "2026-12-05T22:00", "2026-12-05T23:00"],
            "temperature_2m": [-1.0, -2.0, -3.0, 4.0, null],
            "wind_speed_10m": [1.0, 2.0, 3.0, 4.0, 5.0]
          }
        }
        """;

    private static readonly DateOnly Date = new(2026, 12, 5);
    private static readonly Location Stockholm = new("Stockholm", 59.33, 18.07);

    [Fact]
    public async Task GetHourlyAsync_ConvertsToSwedishTimeAndKeepsOnlyThatDay()
    {
        var client = CreateClient(new FakeHandler(HttpStatusCode.OK, SampleJson));

        var hours = await client.GetHourlyAsync(Stockholm, Date);

        // 22:00 UTC den 4:e = 23:00 svensk tid den 4:e → bort.
        // 23:00 UTC den 4:e = 00:00 svensk tid den 5:e → med.
        // 23:00 UTC den 5:e = 00:00 svensk tid den 6:e → bort.
        Assert.Equal(3, hours.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.FromHours(1)), hours[0].Time);
        Assert.Equal(-2.0, hours[0].TemperatureC);
        Assert.Equal(TimeSpan.FromHours(1), hours[0].Time.Offset);
    }

    [Fact]
    public async Task GetHourlyAsync_HandlesMissingValues()
    {
        var json = """{"hourly":{"time":["2026-12-05T10:00"],"temperature_2m":[null],"wind_speed_10m":[null]}}""";
        var client = CreateClient(new FakeHandler(HttpStatusCode.OK, json));

        var hours = await client.GetHourlyAsync(Stockholm, Date);

        Assert.Null(hours[0].TemperatureC);
    }

    [Fact]
    public async Task GetHourlyAsync_UsesDotAsDecimalSeparator_EvenOnSwedishComputer()
    {
        // På en svensk dator skrivs 59.33 som "59,33" om man inte tänker sig för.
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
        try
        {
            var handler = new FakeHandler(HttpStatusCode.OK, SampleJson);

            await CreateClient(handler).GetHourlyAsync(Stockholm, Date);

            var query = handler.LastRequestUri!.Query;
            Assert.Contains("latitude=59.33", query);
            Assert.Contains("start_date=2026-12-04", query);
            Assert.Contains("end_date=2026-12-05", query);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static WeatherClient CreateClient(FakeHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") });
}
