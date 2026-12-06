using Elpriskollen.Api.Prices;

namespace Elpriskollen.Api.Weather;

/// <summary>Väder under en timme. Värdena kan saknas om prognosen inte når så långt.</summary>
public record HourlyWeather(DateTimeOffset Time, double? TemperatureC, double? WindSpeedMs);

/// <summary>En plats som representerar ett elområde när vi hämtar väder.</summary>
public record Location(string Name, double Latitude, double Longitude);

public static class AreaLocations
{
    // En stor stad i varje elområde, från norr till söder.
    private static readonly Dictionary<PriceArea, Location> Locations = new()
    {
        [PriceArea.SE1] = new("Luleå", 65.58, 22.15),
        [PriceArea.SE2] = new("Sundsvall", 62.39, 17.31),
        [PriceArea.SE3] = new("Stockholm", 59.33, 18.07),
        [PriceArea.SE4] = new("Malmö", 55.60, 13.00),
    };

    public static Location For(PriceArea area) => Locations[area];
}
