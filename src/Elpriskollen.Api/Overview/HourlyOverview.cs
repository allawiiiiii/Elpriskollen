using Elpriskollen.Api.Prices;
using Elpriskollen.Api.Weather;

namespace Elpriskollen.Api.Overview;

/// <summary>En timme: snittpriset för timmens kvartar och vädret samtidigt.</summary>
public record HourOverview(DateTimeOffset Hour, decimal AverageSekPerKwh, double? TemperatureC, double? WindSpeedMs);

public record OverviewResponse(DateOnly Date, PriceArea Area, string WeatherLocation, IReadOnlyList<HourOverview> Hours);

public static class HourlyOverview
{
    /// <summary>
    /// Slår ihop kvartspriser och timväder till en rad per timme.
    /// Timmar utan väder får null, timmar utan pris tas inte med.
    /// </summary>
    public static IReadOnlyList<HourOverview> Combine(
        IEnumerable<ElectricityPrice> prices, IEnumerable<HourlyWeather> weather)
    {
        var weatherByHour = weather.ToDictionary(w => StartOfHour(w.Time));

        return prices
            .GroupBy(p => StartOfHour(p.TimeStart))
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                weatherByHour.TryGetValue(g.Key, out var w);
                return new HourOverview(
                    g.Key,
                    Math.Round(g.Average(p => p.SekPerKwh), 4),
                    w?.TemperatureC,
                    w?.WindSpeedMs);
            })
            .ToList();
    }

    // DateTimeOffset jämförs på absolut tidpunkt, så olika offset (+01:00 / +00:00) matchar ändå.
    private static DateTimeOffset StartOfHour(DateTimeOffset t) =>
        new(t.Year, t.Month, t.Day, t.Hour, 0, 0, t.Offset);
}
