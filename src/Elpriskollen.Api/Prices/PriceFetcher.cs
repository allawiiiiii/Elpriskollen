using Microsoft.Extensions.Options;

namespace Elpriskollen.Api.Prices;

/// <summary>
/// Bakgrundsjobb som ser till att dagens (och efter kl. 13 morgondagens) elpriser
/// finns i databasen för alla elområden. Vaknar med jämna mellanrum och hämtar
/// bara det som saknas, så det tar själv igen missade körningar.
/// </summary>
public class PriceFetcher(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<PriceFetcherOptions> options,
    ILogger<PriceFetcher> logger) : BackgroundService
{
    private readonly PriceFetcherOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("PriceFetcher är avstängd i inställningarna.");
            return;
        }

        using var timer = new PeriodicTimer(_options.Interval, clock);

        // Kör direkt vid uppstart, sedan vid varje tick tills appen stängs.
        do
        {
            await FetchMissingPricesAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Ett varv: hämta det som saknas. Publik så att den kan testas utan timer.</summary>
    public async Task FetchMissingPricesAsync(CancellationToken ct)
    {
        // PriceService (och dess DbContext) är scoped, men det här jobbet lever
        // hela appens livstid. Därför skapar vi ett eget scope per varv.
        using var scope = scopeFactory.CreateScope();
        var prices = scope.ServiceProvider.GetRequiredService<PriceService>();

        foreach (var date in DatesToFetch(SwedishTime.Now(clock)))
        {
            foreach (var area in Enum.GetValues<PriceArea>())
            {
                try
                {
                    var result = await prices.GetPricesAsync(date, area, ct);
                    if (result is null)
                        logger.LogInformation("Priser för {Date} i {Area} är inte publicerade än.", date, area);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Ett fel (t.ex. att sajten ligger nere) ska inte krascha hela appen.
                    // Nästa varv försöker igen.
                    logger.LogWarning(ex, "Kunde inte hämta priser för {Date} i {Area}.", date, area);
                }
            }
        }
    }

    /// <summary>Vilka dygn som ska finnas i databasen vid en given svensk tidpunkt.</summary>
    public IEnumerable<DateOnly> DatesToFetch(DateTimeOffset nowInSweden)
    {
        var today = DateOnly.FromDateTime(nowInSweden.DateTime);
        yield return today;

        if (TimeOnly.FromDateTime(nowInSweden.DateTime) >= _options.TomorrowPublishedAt)
            yield return today.AddDays(1);
    }
}
