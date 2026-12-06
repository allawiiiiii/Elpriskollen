using System.Net;
using System.Text.Json.Serialization;

namespace Elpriskollen.Api.Prices;

/// <summary>
/// Hämtar elpriser från elprisetjustnu.se.
/// Exempel-URL: https://www.elprisetjustnu.se/api/v1/prices/2026/12-06_SE3.json
/// </summary>
public class ElprisClient(HttpClient http)
{
    /// <summary>
    /// Returnerar dygnets priser, eller null om de inte är publicerade än
    /// (morgondagens priser släpps runt kl. 13).
    /// </summary>
    public async Task<IReadOnlyList<ElectricityPrice>?> GetPricesAsync(
        DateOnly date, PriceArea area, CancellationToken ct = default)
    {
        var url = $"api/v1/prices/{date:yyyy}/{date:MM-dd}_{area}.json";

        using var response = await http.GetAsync(url, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        var dtos = await response.Content.ReadFromJsonAsync<List<ElprisDto>>(ct) ?? [];
        return dtos
            .Select(d => new ElectricityPrice(d.TimeStart, d.TimeEnd, d.SekPerKwh))
            .ToList();
    }

    // Speglar JSON-formatet från det externa API:t. Hålls privat så att resten
    // av appen bara ser vår egen modell (ElectricityPrice).
    private record ElprisDto(
        [property: JsonPropertyName("SEK_per_kWh")] decimal SekPerKwh,
        [property: JsonPropertyName("time_start")] DateTimeOffset TimeStart,
        [property: JsonPropertyName("time_end")] DateTimeOffset TimeEnd);
}
