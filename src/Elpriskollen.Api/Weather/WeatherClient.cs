using System.Globalization;
using System.Text.Json.Serialization;
using Elpriskollen.Api.Prices;

namespace Elpriskollen.Api.Weather;

/// <summary>
/// Hämtar timvis väderprognos från Open-Meteo (gratis, ingen API-nyckel).
/// Exempel: https://api.open-meteo.com/v1/forecast?latitude=59.33&amp;longitude=18.07&amp;hourly=temperature_2m
/// </summary>
public class WeatherClient(HttpClient http)
{
    /// <summary>Returnerar vädret timme för timme under ett svenskt dygn.</summary>
    public async Task<IReadOnlyList<HourlyWeather>> GetHourlyAsync(
        Location location, DateOnly swedishDate, CancellationToken ct = default)
    {
        // Vi ber om UTC-tider. Ett svenskt dygn börjar 23:00 eller 22:00 UTC dagen innan,
        // så vi hämtar två UTC-dygn och filtrerar fram rätt timmar.
        var url = string.Create(CultureInfo.InvariantCulture,
            $"v1/forecast?latitude={location.Latitude}&longitude={location.Longitude}" +
            $"&hourly=temperature_2m,wind_speed_10m&wind_speed_unit=ms&timezone=GMT" +
            $"&start_date={swedishDate.AddDays(-1):yyyy-MM-dd}&end_date={swedishDate:yyyy-MM-dd}");

        var response = await http.GetFromJsonAsync<OpenMeteoResponse>(url, ct);
        if (response?.Hourly is not { } hourly)
            return [];

        return hourly.Time
            .Select((time, i) => new HourlyWeather(
                SwedishTime.ToSwedish(new DateTimeOffset(DateTime.Parse(time, CultureInfo.InvariantCulture), TimeSpan.Zero)),
                hourly.Temperature.ElementAtOrDefault(i),
                hourly.WindSpeed.ElementAtOrDefault(i)))
            .Where(w => DateOnly.FromDateTime(w.Time.DateTime) == swedishDate)
            .ToList();
    }

    private record OpenMeteoResponse(HourlyData? Hourly);

    private record HourlyData(
        [property: JsonPropertyName("time")] List<string> Time,
        [property: JsonPropertyName("temperature_2m")] List<double?> Temperature,
        [property: JsonPropertyName("wind_speed_10m")] List<double?> WindSpeed);
}
