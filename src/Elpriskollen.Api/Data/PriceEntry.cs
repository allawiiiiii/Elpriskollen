using Elpriskollen.Api.Prices;

namespace Elpriskollen.Api.Data;

/// <summary>En rad i tabellen Prices: priset under en kvart i ett elområde.</summary>
public class PriceEntry
{
    public int Id { get; set; }
    public PriceArea Area { get; set; }

    /// <summary>Svenskt datum som kvarten tillhör. Gör det enkelt att hämta ett helt dygn.</summary>
    public DateOnly Date { get; set; }

    public DateTimeOffset TimeStart { get; set; }
    public DateTimeOffset TimeEnd { get; set; }
    public decimal SekPerKwh { get; set; }
}
