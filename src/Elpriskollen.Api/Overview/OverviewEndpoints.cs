using Elpriskollen.Api.Prices;
using Elpriskollen.Api.Weather;

namespace Elpriskollen.Api.Overview;

public static class OverviewEndpoints
{
    public static void MapOverviewEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /overview?area=SE3&date=2026-12-06
        app.MapGet("/overview", GetOverview)
            .WithTags("Översikt")
            .WithName("GetOverview")
            .WithSummary("Elpris och väder timme för timme under ett dygn.");

        // GET /weather?area=SE3&date=2026-12-06
        app.MapGet("/weather", async (PriceArea area, DateOnly? date, WeatherService weather, TimeProvider clock, CancellationToken ct) =>
                TypedResults.Ok(await weather.GetHourlyAsync(area, date ?? SwedishTime.Today(clock), ct)))
            .WithTags("Väder")
            .WithName("GetWeather");
    }

    private static async Task<IResult> GetOverview(
        PriceArea area, DateOnly? date, PriceService prices, WeatherService weather,
        TimeProvider clock, ILoggerFactory loggers, CancellationToken ct)
    {
        var day = date ?? SwedishTime.Today(clock);

        var dayPrices = await prices.GetPricesAsync(day, area, ct);
        if (dayPrices is null)
            return TypedResults.NotFound($"Inga priser publicerade för {day:yyyy-MM-dd} i {area} ännu.");

        // Vädret är "bra att ha": om Open-Meteo krånglar visar vi priserna ändå.
        IReadOnlyList<HourlyWeather> hourlyWeather = [];
        try
        {
            hourlyWeather = await weather.GetHourlyAsync(area, day, ct);
        }
        catch (HttpRequestException ex)
        {
            loggers.CreateLogger(nameof(OverviewEndpoints)).LogWarning(ex, "Kunde inte hämta väder för {Area} {Date}.", area, day);
        }

        return TypedResults.Ok(new OverviewResponse(
            day, area, AreaLocations.For(area).Name, HourlyOverview.Combine(dayPrices, hourlyWeather)));
    }
}
