using Elpriskollen.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Elpriskollen.Api.Prices;

/// <summary>
/// Ger elpriser för ett dygn. Läser i första hand från databasen och hämtar bara
/// från elprisetjustnu.se när priserna saknas ("cache-aside").
/// </summary>
public class PriceService(ElpriskollenDbContext db, ElprisClient client)
{
    public async Task<IReadOnlyList<ElectricityPrice>?> GetPricesAsync(
        DateOnly date, PriceArea area, CancellationToken ct = default)
    {
        var stored = await db.Prices
            .AsNoTracking()
            .Where(p => p.Area == area && p.Date == date)
            .ToListAsync(ct);

        if (stored.Count > 0)
        {
            // SQLite kan inte sortera på DateTimeOffset i SQL, så vi sorterar i minnet (max 96 rader).
            return stored
                .OrderBy(p => p.TimeStart)
                .Select(p => new ElectricityPrice(p.TimeStart, p.TimeEnd, p.SekPerKwh))
                .ToList();
        }

        var fetched = await client.GetPricesAsync(date, area, ct);
        if (fetched is null || fetched.Count == 0)
            return fetched;

        db.Prices.AddRange(fetched.Select(p => new PriceEntry
        {
            Area = area,
            Date = date,
            TimeStart = p.TimeStart,
            TimeEnd = p.TimeEnd,
            SekPerKwh = p.SekPerKwh,
        }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Två anrop samtidigt kan båda hämta och försöka spara samma dygn.
            // Det unika indexet stoppar dubbletten – priserna vi har är ändå korrekta.
        }

        return fetched;
    }
}
