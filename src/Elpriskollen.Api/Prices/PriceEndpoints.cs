namespace Elpriskollen.Api.Prices;

/// <summary>Svar från /prices/cheapest.</summary>
public record CheapestWindowResponse(
    PriceArea Area,
    int Hours,
    PriceWindow Cheapest,
    PriceWindow? IfStartedNow,
    decimal? SavingsPercent);

/// <summary>Svar från /prices/stats.</summary>
public record DailyStatsResponse(
    DateOnly Date,
    PriceArea Area,
    DailyStats Stats,
    decimal? LastWeekAverageSekPerKwh,
    decimal? ChangeFromLastWeekPercent);

public static class PriceEndpoints
{
    private const int MaxHours = 24;

    public static void MapPriceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/prices").WithTags("Elpriser");

        // GET /prices/today?area=SE3
        group.MapGet("/today", (PriceArea area, PriceService prices, TimeProvider clock, CancellationToken ct) =>
                GetForDate(SwedishTime.Today(clock), area, prices, ct))
            .WithName("GetTodaysPrices");

        // GET /prices/cheapest?area=SE3&hours=3
        group.MapGet("/cheapest", GetCheapestWindow)
            .WithName("GetCheapestWindow")
            .WithSummary("Billigaste sammanhängande perioden från och med nu (idag + imorgon om publicerat).");

        // GET /prices/stats?area=SE3&date=2026-12-06
        group.MapGet("/stats", GetDailyStats)
            .WithName("GetDailyStats")
            .WithSummary("Snitt, högsta/lägsta och jämförelse med samma veckodag förra veckan.");

        // GET /prices/2026-12-06?area=SE3
        // (Fasta ord som "today" och "cheapest" matchas före {date}, så ordningen spelar ingen roll.)
        group.MapGet("/{date}", (DateOnly date, PriceArea area, PriceService prices, CancellationToken ct) =>
                GetForDate(date, area, prices, ct))
            .WithName("GetPricesForDate");
    }

    private static async Task<IResult> GetForDate(
        DateOnly date, PriceArea area, PriceService prices, CancellationToken ct)
    {
        var result = await prices.GetPricesAsync(date, area, ct);
        return result is null
            ? TypedResults.NotFound($"Inga priser publicerade för {date:yyyy-MM-dd} i {area} ännu.")
            : TypedResults.Ok(result);
    }

    private static async Task<IResult> GetCheapestWindow(
        PriceArea area, int hours, PriceService prices, TimeProvider clock, CancellationToken ct)
    {
        if (hours is < 1 or > MaxHours)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["hours"] = [$"Antal timmar måste vara mellan 1 och {MaxHours}."],
            });
        }

        var now = clock.GetUtcNow();
        var today = SwedishTime.Today(clock);

        // Dagens priser + morgondagens om de är publicerade, från den kvart som pågår just nu.
        var upcoming = new List<ElectricityPrice>();
        foreach (var date in new[] { today, today.AddDays(1) })
            upcoming.AddRange(await prices.GetPricesAsync(date, area, ct) ?? []);
        upcoming = upcoming.Where(p => p.TimeEnd > now).ToList();

        var duration = TimeSpan.FromHours(hours);
        var cheapest = PriceAnalysis.FindCheapestWindow(upcoming, duration);
        if (cheapest is null)
        {
            return TypedResults.NotFound(
                $"Det finns inte {hours} timmar kvar med kända priser. Morgondagens priser publiceras runt kl. 13.");
        }

        var ifStartedNow = PriceAnalysis.WindowStartingAtFirst(upcoming, duration);
        decimal? savings = ifStartedNow is { AverageSekPerKwh: > 0 }
            ? Math.Round((1 - cheapest.AverageSekPerKwh / ifStartedNow.AverageSekPerKwh) * 100, 1)
            : null;

        return TypedResults.Ok(new CheapestWindowResponse(area, hours, cheapest, ifStartedNow, savings));
    }

    private static async Task<IResult> GetDailyStats(
        PriceArea area, DateOnly? date, PriceService prices, TimeProvider clock, CancellationToken ct)
    {
        var day = date ?? SwedishTime.Today(clock);

        var dayPrices = await prices.GetPricesAsync(day, area, ct);
        var stats = dayPrices is null ? null : PriceAnalysis.CalculateStats(dayPrices);
        if (stats is null)
            return TypedResults.NotFound($"Inga priser publicerade för {day:yyyy-MM-dd} i {area} ännu.");

        // Samma veckodag förra veckan ger en rättvis jämförelse (vardag mot vardag, helg mot helg).
        var lastWeek = await prices.GetPricesAsync(day.AddDays(-7), area, ct);
        var lastWeekAverage = lastWeek is { Count: > 0 }
            ? Math.Round(lastWeek.Average(p => p.SekPerKwh), 4)
            : (decimal?)null;
        decimal? change = lastWeekAverage is > 0
            ? Math.Round((stats.AverageSekPerKwh / lastWeekAverage.Value - 1) * 100, 1)
            : null;

        return TypedResults.Ok(new DailyStatsResponse(day, area, stats, lastWeekAverage, change));
    }
}
