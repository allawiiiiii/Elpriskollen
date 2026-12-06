using Elpriskollen.Api.Prices;

namespace Elpriskollen.Tests;

/// <summary>Hjälpmetoder för att bygga prislistor i tester.</summary>
public static class TestPrices
{
    public static readonly TimeSpan Cet = TimeSpan.FromHours(1);
    public static readonly DateTimeOffset Midnight = new(2026, 12, 5, 0, 0, 0, Cet);

    /// <summary>Kvartspriser som följer direkt på varandra, med start vid midnatt.</summary>
    public static List<ElectricityPrice> Quarters(params decimal[] prices) =>
        Slots(TimeSpan.FromMinutes(15), prices);

    /// <summary>Timpriser (så såg det ut före oktober 2025).</summary>
    public static List<ElectricityPrice> Hours(params decimal[] prices) =>
        Slots(TimeSpan.FromHours(1), prices);

    private static List<ElectricityPrice> Slots(TimeSpan length, decimal[] prices) =>
        prices.Select((p, i) => new ElectricityPrice(Midnight + i * length, Midnight + (i + 1) * length, p)).ToList();
}
