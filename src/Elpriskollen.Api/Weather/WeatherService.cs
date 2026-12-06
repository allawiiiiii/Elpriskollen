using Elpriskollen.Api.Prices;
using Microsoft.Extensions.Caching.Memory;

namespace Elpriskollen.Api.Weather;

/// <summary>
/// Väder per elområde, cachat i minnet. Prognoser ändras hela tiden, så de sparas
/// inte i databasen – men vi frågar Open-Meteo högst en gång per halvtimme.
/// </summary>
public class WeatherService(WeatherClient client, IMemoryCache cache)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    public async Task<IReadOnlyList<HourlyWeather>> GetHourlyAsync(
        PriceArea area, DateOnly date, CancellationToken ct = default)
    {
        var result = await cache.GetOrCreateAsync((nameof(WeatherService), area, date), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return client.GetHourlyAsync(AreaLocations.For(area), date, ct);
        });
        return result ?? [];
    }
}
