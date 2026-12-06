using System.Net;
using System.Text.RegularExpressions;
using Elpriskollen.Api.Data;
using Elpriskollen.Api.Prices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Elpriskollen.Tests;

public partial class PriceFetcherTests : IDisposable
{
    private static readonly TimeSpan Cet = TimeSpan.FromHours(1); // vintertid i Sverige
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly DateOnly Tomorrow = Today.AddDays(1);
    private const int AreaCount = 4;

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly FakeTimeProvider _clock = new();
    private readonly ServiceProvider _services;
    private readonly HashSet<DateOnly> _unpublished = [];
    private readonly FakeHandler _handler;

    public PriceFetcherTests()
    {
        _connection.Open();
        _handler = new FakeHandler(Respond);

        _services = BuildServices(_handler);

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ElpriskollenDbContext>().Database.Migrate();
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(12, 59, false)]
    [InlineData(13, 0, true)]
    [InlineData(23, 45, true)]
    public void DatesToFetch_IncludesTomorrowFromOnePm(int hour, int minute, bool includesTomorrow)
    {
        var now = new DateTimeOffset(Today.ToDateTime(new TimeOnly(hour, minute)), Cet);

        var dates = CreateFetcher().DatesToFetch(now).ToList();

        Assert.Equal(includesTomorrow ? [Today, Tomorrow] : [Today], dates);
    }

    [Fact]
    public async Task Morning_FetchesTodayForAllAreas()
    {
        SetSwedishTime(10, 0);

        await CreateFetcher().FetchMissingPricesAsync(CancellationToken.None);

        Assert.Equal(AreaCount, _handler.CallCount);
        Assert.Equal(AreaCount, await CountStoredAsync(Today));
        Assert.Equal(0, await CountStoredAsync(Tomorrow));
    }

    [Fact]
    public async Task Afternoon_AlsoFetchesTomorrow()
    {
        SetSwedishTime(14, 0);

        await CreateFetcher().FetchMissingPricesAsync(CancellationToken.None);

        Assert.Equal(2 * AreaCount, _handler.CallCount);
        Assert.Equal(AreaCount, await CountStoredAsync(Tomorrow));
    }

    [Fact]
    public async Task SecondRun_DoesNotCallApiAgain()
    {
        SetSwedishTime(14, 0);
        var fetcher = CreateFetcher();

        await fetcher.FetchMissingPricesAsync(CancellationToken.None);
        await fetcher.FetchMissingPricesAsync(CancellationToken.None);

        Assert.Equal(2 * AreaCount, _handler.CallCount);
    }

    [Fact]
    public async Task LatePrices_AreRetriedOnNextRun()
    {
        SetSwedishTime(13, 0);
        _unpublished.Add(Tomorrow);
        var fetcher = CreateFetcher();

        await fetcher.FetchMissingPricesAsync(CancellationToken.None);
        Assert.Equal(0, await CountStoredAsync(Tomorrow));

        // En halvtimme senare har priserna publicerats.
        _unpublished.Clear();
        _clock.Advance(TimeSpan.FromMinutes(30));
        await fetcher.FetchMissingPricesAsync(CancellationToken.None);

        Assert.Equal(AreaCount, await CountStoredAsync(Tomorrow));
    }

    [Fact]
    public async Task ServerError_DoesNotThrow()
    {
        SetSwedishTime(10, 0);
        var failingHandler = new FakeHandler(HttpStatusCode.InternalServerError, "");
        using var services = BuildServices(failingHandler);
        var fetcher = CreateFetcher(services);

        // Ska logga varningar men inte kasta – annars stannar hela appen.
        await fetcher.FetchMissingPricesAsync(CancellationToken.None);

        Assert.Equal(AreaCount, failingHandler.CallCount);
    }

    [Fact]
    public void SwedishToday_ChangesAtSwedishMidnight_NotUtcMidnight()
    {
        // 23:30 UTC den 5 december är 00:30 den 6 december i Sverige.
        _clock.SetUtcNow(new DateTimeOffset(2026, 12, 5, 23, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 12, 6), SwedishTime.Today(_clock));
    }

    /// <summary>Samma tjänster som i Program.cs, men med låtsas-nätverk och minnesdatabas.</summary>
    private ServiceProvider BuildServices(FakeHandler handler)
    {
        var services = new ServiceCollection();
        services.AddDbContext<ElpriskollenDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped(_ => new ElprisClient(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") }));
        services.AddScoped<PriceService>();
        return services.BuildServiceProvider();
    }

    private PriceFetcher CreateFetcher(IServiceProvider? services = null) => new(
        (services ?? _services).GetRequiredService<IServiceScopeFactory>(),
        _clock,
        Options.Create(new PriceFetcherOptions()),
        NullLogger<PriceFetcher>.Instance);

    private void SetSwedishTime(int hour, int minute) =>
        _clock.SetUtcNow(new DateTimeOffset(Today.ToDateTime(new TimeOnly(hour, minute)), Cet));

    private async Task<int> CountStoredAsync(DateOnly date)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ElpriskollenDbContext>();
        return await db.Prices.CountAsync(p => p.Date == date);
    }

    /// <summary>Svarar med en kvart för det datum som står i URL:en, t.ex. ".../2026/12-05_SE3.json".</summary>
    private (HttpStatusCode, string) Respond(Uri uri)
    {
        var match = PriceUrl().Match(uri.AbsolutePath);
        var date = new DateOnly(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));

        if (_unpublished.Contains(date))
            return (HttpStatusCode.NotFound, "");

        var start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Cet);
        var json = $$"""
            [{"SEK_per_kWh":1.5,"time_start":"{{start:yyyy-MM-ddTHH:mm:sszzz}}","time_end":"{{start.AddMinutes(15):yyyy-MM-ddTHH:mm:sszzz}}"}]
            """;
        return (HttpStatusCode.OK, json);
    }

    [GeneratedRegex(@"/(\d{4})/(\d{2})-(\d{2})_SE\d\.json$")]
    private static partial Regex PriceUrl();
}
