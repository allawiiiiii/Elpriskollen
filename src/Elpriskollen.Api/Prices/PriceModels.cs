namespace Elpriskollen.Api.Prices;

/// <summary>Sveriges fyra elområden, från norr (SE1) till söder (SE4).</summary>
public enum PriceArea
{
    SE1,
    SE2,
    SE3,
    SE4,
}

/// <summary>Elpriset under ett tidsintervall (en kvart).</summary>
public record ElectricityPrice(
    DateTimeOffset TimeStart,
    DateTimeOffset TimeEnd,
    decimal SekPerKwh);
