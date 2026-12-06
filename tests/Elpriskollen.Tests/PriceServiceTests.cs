using System.Net;
using Elpriskollen.Api.Data;
using Elpriskollen.Api.Prices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Elpriskollen.Tests;

/// <summary>
/// Testar PriceService mot en riktig SQLite-databas som bara finns i minnet
/// så länge testet körs.
/// </summary>
public class PriceServiceTests : IDisposable
{
    private static readonly DateOnly Date = new(2026, 12, 5);

    // In-memory-databasen lever bara så länge anslutningen är öppen.
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ElpriskollenDbContext _db;

    public PriceServiceTests()
    {
        _connection.Open();
        _db = new ElpriskollenDbContext(
            new DbContextOptionsBuilder<ElpriskollenDbContext>().UseSqlite(_connection).Options);
        _db.Database.Migrate();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task FirstCall_FetchesFromApiAndSavesToDatabase()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, ElprisClientTests.SampleJson);
        var service = CreateService(handler);

        var prices = await service.GetPricesAsync(Date, PriceArea.SE3);

        Assert.Equal(2, prices?.Count);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(2, await _db.Prices.CountAsync(p => p.Area == PriceArea.SE3 && p.Date == Date));
    }

    [Fact]
    public async Task SecondCall_ReadsFromDatabaseWithoutCallingApi()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, ElprisClientTests.SampleJson);
        var service = CreateService(handler);

        await service.GetPricesAsync(Date, PriceArea.SE3);
        var prices = await service.GetPricesAsync(Date, PriceArea.SE3);

        Assert.Equal(1, handler.CallCount);
        Assert.NotNull(prices);
        Assert.Equal(1.73524m, prices[0].SekPerKwh);
        Assert.True(prices[0].TimeStart < prices[1].TimeStart, "Priserna ska vara sorterade på tid.");
    }

    [Fact]
    public async Task DifferentArea_IsFetchedSeparately()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, ElprisClientTests.SampleJson);
        var service = CreateService(handler);

        await service.GetPricesAsync(Date, PriceArea.SE3);
        await service.GetPricesAsync(Date, PriceArea.SE4);

        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task UnpublishedPrices_ReturnNullAndSaveNothing()
    {
        var service = CreateService(new FakeHandler(HttpStatusCode.NotFound, ""));

        var prices = await service.GetPricesAsync(Date, PriceArea.SE3);

        Assert.Null(prices);
        Assert.Equal(0, await _db.Prices.CountAsync());
    }

    private PriceService CreateService(FakeHandler handler) =>
        new(_db, new ElprisClient(new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") }));
}
