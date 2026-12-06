using Elpriskollen.Api.Overview;
using Elpriskollen.Api.Weather;
using static Elpriskollen.Tests.TestPrices;

namespace Elpriskollen.Tests;

public class HourlyOverviewTests
{
    [Fact]
    public void Combine_AveragesQuartersPerHour()
    {
        var hours = HourlyOverview.Combine(Quarters(1m, 2m, 3m, 4m, 10m, 10m, 10m, 10m), []);

        Assert.Equal(2, hours.Count);
        Assert.Equal(2.5m, hours[0].AverageSekPerKwh);
        Assert.Equal(10m, hours[1].AverageSekPerKwh);
    }

    [Fact]
    public void Combine_MatchesWeatherOnSameInstant_EvenWithDifferentOffsets()
    {
        // 00:00 svensk tid = 23:00 UTC dagen innan.
        var weather = new HourlyWeather(new DateTimeOffset(2026, 12, 4, 23, 0, 0, TimeSpan.Zero), -3.5, 4.2);

        var hours = HourlyOverview.Combine(Quarters(1m, 1m, 1m, 1m), [weather]);

        Assert.Equal(-3.5, hours[0].TemperatureC);
        Assert.Equal(4.2, hours[0].WindSpeedMs);
    }

    [Fact]
    public void Combine_LeavesWeatherEmpty_WhenMissing()
    {
        var hours = HourlyOverview.Combine(Quarters(1m, 1m, 1m, 1m), []);

        Assert.Null(hours[0].TemperatureC);
        Assert.Null(hours[0].WindSpeedMs);
    }
}
