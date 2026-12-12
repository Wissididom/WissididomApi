using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>Today's sunrise and sunset for a place, from Open-Meteo (https://open-meteo.com), which needs no API key.</summary>
public class SunService(IHttpClientFactory httpClientFactory, IMemoryCache cache, GeocodingService geocoding)
{
    public const string Service = "The sunrise service";
    public const string ForecastUrl = "https://api.open-meteo.com/v1/forecast";

    /// <param name="Location">The place.</param>
    /// <param name="Sunrise">Local time of sunrise, or null during polar day or night.</param>
    /// <param name="Sunset">Local time of sunset, or null during polar day or night.</param>
    /// <param name="Daylight">How long the sun is up today.</param>
    public record SunTimes(GeocodingService.Location Location, TimeOnly? Sunrise, TimeOnly? Sunset, TimeSpan Daylight);

    /// <summary>Returns today's sun times in the place's local time, or null if the place can't be found.</summary>
    public async Task<SunTimes?> GetToday(string location, CancellationToken cancellationToken)
    {
        var place = await geocoding.Find(location, Service, cancellationToken);
        if (place is null)
            return null;
        var key = $"sun:{place.Latitude}:{place.Longitude}";
        if (cache.TryGetValue(key, out SunTimes? cached))
            return cached;

        var url = QueryHelpers.AddQueryString(ForecastUrl, new Dictionary<string, string?>
        {
            ["latitude"] = place.Latitude.ToString(CultureInfo.InvariantCulture),
            ["longitude"] = place.Longitude.ToString(CultureInfo.InvariantCulture),
            ["daily"] = "sunrise,sunset,daylight_duration",
            // Today in the place's own time zone, with local times
            ["timezone"] = "auto",
            ["forecast_days"] = "1",
        });
        var response = await ExternalJson.Get<ForecastResponse>(httpClientFactory.CreateClient(ExternalJson.HttpClientName),
            url, Service, cancellationToken);
        var daily = response!.Daily;
        if (daily?.DaylightDuration is not { Length: > 0 } daylight || daylight[0] is not { } seconds || !double.IsFinite(seconds))
            throw new UpstreamUnavailableException(Service);

        var duration = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 86400));
        // During polar night or day Open-Meteo reports midnight for both, so only use the times when the sun really rises and sets
        var hasSunriseAndSunset = duration > TimeSpan.Zero && duration < TimeSpan.FromHours(24);
        var times = new SunTimes(place,
            hasSunriseAndSunset ? ParseTime(daily.Sunrise) : null,
            hasSunriseAndSunset ? ParseTime(daily.Sunset) : null,
            duration);
        cache.Set(key, times, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1), Size = 1 });
        return times;
    }

    private static TimeOnly? ParseTime(string?[]? values) =>
        values is { Length: > 0 } && DateTime.TryParseExact(values[0], "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var value)
            ? TimeOnly.FromDateTime(value)
            : null;

    private class ForecastResponse
    {
        [JsonPropertyName("daily")] public DailyData? Daily { get; set; }
    }

    private class DailyData
    {
        [JsonPropertyName("sunrise")] public string?[]? Sunrise { get; set; }
        [JsonPropertyName("sunset")] public string?[]? Sunset { get; set; }
        [JsonPropertyName("daylight_duration")] public double?[]? DaylightDuration { get; set; }
    }
}
