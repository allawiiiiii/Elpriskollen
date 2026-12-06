namespace Elpriskollen.Api.Prices;

/// <summary>Ett sammanhängande tidsfönster och dess snittpris.</summary>
public record PriceWindow(DateTimeOffset Start, DateTimeOffset End, decimal AverageSekPerKwh);

/// <summary>Ett enskilt pris vid en viss tidpunkt (t.ex. dygnets lägsta).</summary>
public record PricePoint(DateTimeOffset Time, decimal SekPerKwh);

/// <summary>Sammanfattning av ett dygns elpriser.</summary>
public record DailyStats(
    decimal AverageSekPerKwh,
    PricePoint Lowest,
    PricePoint Highest,
    PriceWindow CheapestHour,
    PriceWindow MostExpensiveHour);

/// <summary>
/// Ren logik för att analysera elpriser. Inga beroenden till databas eller nätverk,
/// så allt här kan testas med vanliga listor.
/// </summary>
public static class PriceAnalysis
{
    /// <summary>
    /// Hittar det sammanhängande fönster av given längd som har lägst snittpris.
    /// Returnerar null om det inte finns tillräckligt många priser.
    /// </summary>
    /// <remarks>
    /// Glidande fönster: i stället för att summera om varje fönster (O(n·k)) lägger vi
    /// till nästa pris och drar bort det som faller ur fönstret (O(n)).
    /// Förutsätter att priserna är sorterade och följer direkt på varandra.
    /// </remarks>
    public static PriceWindow? FindCheapestWindow(IReadOnlyList<ElectricityPrice> prices, TimeSpan duration) =>
        FindWindow(prices, duration, cheapest: true);

    /// <summary>Samma som <see cref="FindCheapestWindow"/>, men dyraste fönstret.</summary>
    public static PriceWindow? FindMostExpensiveWindow(IReadOnlyList<ElectricityPrice> prices, TimeSpan duration) =>
        FindWindow(prices, duration, cheapest: false);

    /// <summary>Snittpriset om man startar direkt vid första priset i listan.</summary>
    public static PriceWindow? WindowStartingAtFirst(IReadOnlyList<ElectricityPrice> prices, TimeSpan duration)
    {
        var size = SlotsFor(prices, duration);
        if (size is null)
            return null;

        return ToWindow(prices, 0, size.Value, prices.Take(size.Value).Sum(p => p.SekPerKwh));
    }

    public static DailyStats? CalculateStats(IReadOnlyList<ElectricityPrice> prices)
    {
        if (prices.Count == 0)
            return null;

        var lowest = prices.MinBy(p => p.SekPerKwh)!;
        var highest = prices.MaxBy(p => p.SekPerKwh)!;
        var oneHour = TimeSpan.FromHours(1);

        return new DailyStats(
            AverageSekPerKwh: Round(prices.Average(p => p.SekPerKwh)),
            Lowest: new PricePoint(lowest.TimeStart, lowest.SekPerKwh),
            Highest: new PricePoint(highest.TimeStart, highest.SekPerKwh),
            CheapestHour: FindCheapestWindow(prices, oneHour)!,
            MostExpensiveHour: FindMostExpensiveWindow(prices, oneHour)!);
    }

    private static PriceWindow? FindWindow(IReadOnlyList<ElectricityPrice> prices, TimeSpan duration, bool cheapest)
    {
        var size = SlotsFor(prices, duration);
        if (size is null)
            return null;

        // Summan av det första fönstret.
        var sum = 0m;
        for (var i = 0; i < size; i++)
            sum += prices[i].SekPerKwh;

        var bestSum = sum;
        var bestStart = 0;

        // Skjut fönstret ett steg i taget: + nytt pris, − pris som faller ur.
        for (var end = size.Value; end < prices.Count; end++)
        {
            sum += prices[end].SekPerKwh - prices[end - size.Value].SekPerKwh;

            if (cheapest ? sum < bestSum : sum > bestSum)
            {
                bestSum = sum;
                bestStart = end - size.Value + 1;
            }
        }

        return ToWindow(prices, bestStart, size.Value, bestSum);
    }

    /// <summary>Hur många prisintervall (kvartar eller timmar) som ryms i den önskade längden.</summary>
    private static int? SlotsFor(IReadOnlyList<ElectricityPrice> prices, TimeSpan duration)
    {
        if (prices.Count == 0 || duration <= TimeSpan.Zero)
            return null;

        var slotLength = prices[0].TimeEnd - prices[0].TimeStart;
        var size = (int)Math.Ceiling(duration / slotLength);
        return size <= prices.Count ? size : null;
    }

    private static PriceWindow ToWindow(IReadOnlyList<ElectricityPrice> prices, int start, int size, decimal sum) =>
        new(prices[start].TimeStart, prices[start + size - 1].TimeEnd, Round(sum / size));

    private static decimal Round(decimal value) => Math.Round(value, 4);
}
