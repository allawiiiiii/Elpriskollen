using Elpriskollen.Api.Prices;
using static Elpriskollen.Tests.TestPrices;

namespace Elpriskollen.Tests;

public class PriceAnalysisTests
{
    [Fact]
    public void CheapestWindow_FindsLowestConsecutiveRun()
    {
        //                      0     1     2     3     4     5
        var prices = Hours(2.0m, 1.0m, 0.5m, 0.6m, 3.0m, 0.1m);

        var window = PriceAnalysis.FindCheapestWindow(prices, TimeSpan.FromHours(2));

        // 0.5 + 0.6 (kl 02–04) är billigast – inte 0.1 ensamt, den har en dyr granne.
        Assert.NotNull(window);
        Assert.Equal(Midnight.AddHours(2), window.Start);
        Assert.Equal(Midnight.AddHours(4), window.End);
        Assert.Equal(0.55m, window.AverageSekPerKwh);
    }

    [Fact]
    public void CheapestWindow_CanBeAtTheVeryEnd()
    {
        var prices = Hours(5m, 4m, 3m, 2m, 1m);

        var window = PriceAnalysis.FindCheapestWindow(prices, TimeSpan.FromHours(2));

        Assert.Equal(Midnight.AddHours(3), window?.Start);
        Assert.Equal(Midnight.AddHours(5), window?.End);
    }

    [Fact]
    public void CheapestWindow_UsesQuarterSlots()
    {
        // 8 kvartar = 2 timmar. 1 timme = 4 kvartar; billigast är kvart 2–5.
        var prices = Quarters(9m, 9m, 1m, 1m, 1m, 1m, 9m, 9m);

        var window = PriceAnalysis.FindCheapestWindow(prices, TimeSpan.FromHours(1));

        Assert.Equal(Midnight.AddMinutes(30), window?.Start);
        Assert.Equal(1m, window?.AverageSekPerKwh);
    }

    [Fact]
    public void CheapestWindow_RoundsUpToWholeSlots()
    {
        // 50 minuter ryms inte i 3 kvartar, så fönstret blir 4 kvartar.
        var window = PriceAnalysis.FindCheapestWindow(Quarters(1m, 1m, 1m, 1m, 1m), TimeSpan.FromMinutes(50));

        Assert.Equal(TimeSpan.FromHours(1), window!.End - window.Start);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CheapestWindow_ReturnsNull_ForNonPositiveDuration(int hours) =>
        Assert.Null(PriceAnalysis.FindCheapestWindow(Hours(1m, 2m), TimeSpan.FromHours(hours)));

    [Fact]
    public void CheapestWindow_ReturnsNull_WhenNotEnoughPrices() =>
        Assert.Null(PriceAnalysis.FindCheapestWindow(Hours(1m, 2m), TimeSpan.FromHours(3)));

    [Fact]
    public void CheapestWindow_ReturnsNull_ForEmptyList() =>
        Assert.Null(PriceAnalysis.FindCheapestWindow([], TimeSpan.FromHours(1)));

    [Fact]
    public void MostExpensiveWindow_FindsHighestRun()
    {
        var window = PriceAnalysis.FindMostExpensiveWindow(Hours(1m, 5m, 6m, 1m), TimeSpan.FromHours(2));

        Assert.Equal(Midnight.AddHours(1), window?.Start);
        Assert.Equal(5.5m, window?.AverageSekPerKwh);
    }

    /// <summary>
    /// Jämför den snabba algoritmen med en enkel men långsam "prova alla"-lösning
    /// på slumpade priser. Fångar off-by-one-fel som handskrivna exempel kan missa.
    /// </summary>
    [Theory]
    [InlineData(1, 96, 1)]
    [InlineData(2, 96, 3)]
    [InlineData(3, 192, 5)]
    [InlineData(4, 10, 10)]
    public void CheapestWindow_MatchesBruteForce(int seed, int count, int windowSize)
    {
        var random = new Random(seed);
        var prices = Quarters(Enumerable.Range(0, count).Select(_ => (decimal)random.Next(0, 500) / 100).ToArray());

        var fast = PriceAnalysis.FindCheapestWindow(prices, TimeSpan.FromMinutes(15 * windowSize));

        var bruteForceBest = Enumerable.Range(0, count - windowSize + 1)
            .Select(start => prices.Skip(start).Take(windowSize).Average(p => p.SekPerKwh))
            .Min();
        Assert.Equal(Math.Round(bruteForceBest, 4), fast?.AverageSekPerKwh);
    }

    [Fact]
    public void WindowStartingAtFirst_AveragesFromTheStart()
    {
        var window = PriceAnalysis.WindowStartingAtFirst(Hours(3m, 1m, 0m), TimeSpan.FromHours(2));

        Assert.Equal(Midnight, window?.Start);
        Assert.Equal(2m, window?.AverageSekPerKwh);
    }

    [Fact]
    public void Stats_SummarizesTheDay()
    {
        // Två timmar à fyra kvartar.
        var prices = Quarters(1m, 2m, 3m, 4m, 5m, 6m, 7m, 8m);

        var stats = PriceAnalysis.CalculateStats(prices);

        Assert.NotNull(stats);
        Assert.Equal(4.5m, stats.AverageSekPerKwh);
        Assert.Equal(new PricePoint(Midnight, 1m), stats.Lowest);
        Assert.Equal(new PricePoint(Midnight.AddMinutes(105), 8m), stats.Highest);
        Assert.Equal(Midnight, stats.CheapestHour.Start);
        Assert.Equal(2.5m, stats.CheapestHour.AverageSekPerKwh);
        Assert.Equal(Midnight.AddHours(1), stats.MostExpensiveHour.Start);
    }

    [Fact]
    public void Stats_ReturnsNull_ForEmptyList() =>
        Assert.Null(PriceAnalysis.CalculateStats([]));
}
