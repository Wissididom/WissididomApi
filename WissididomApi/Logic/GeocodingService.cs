using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>Finds places by name with Open-Meteo's geocoding API, which needs no API key.</summary>
public class GeocodingService(IHttpClientFactory httpClientFactory, IMemoryCache cache)
{
    public const string GeocodingUrl = "https://geocoding-api.open-meteo.com/v1/search";
    public const int MaxNameLength = 100;

    public record Location(string Name, string? Country, double Latitude, double Longitude, string? TimeZone)
    {
        public string DisplayName => Country is null ? Name : $"{Name}, {Country}";
    }

    /// <summary>
    /// Returns the best match for a place name, or null if there is none. <paramref name="service"/> names the
    /// service in the 503 message if Open-Meteo is unavailable, e.g. "The weather service".
    /// </summary>
    public async Task<Location?> Find(string name, string service, CancellationToken cancellationToken)
    {
        name = name.Trim();
        var key = $"geocode:{name.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out Location? cached))
            return cached;
        var url = QueryHelpers.AddQueryString(GeocodingUrl, new Dictionary<string, string?>
        {
            ["name"] = name,
            ["count"] = "1",
            ["language"] = "en",
            ["format"] = "json",
        });
        var response = await ExternalJson.Get<GeocodingResponse>(
            httpClientFactory.CreateClient(ExternalJson.HttpClientName), url, service, cancellationToken);
        var result = response!.Results?.FirstOrDefault();
        var location = result?.Name is null
            ? null
            : new Location(ChatText.Clean(result.Name), result.Country is null ? null : ChatText.Clean(result.Country),
                result.Latitude, result.Longitude, result.TimeZone);
        cache.Set(key, location, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1), Size = 1 });
        return location;
    }

    private class GeocodingResponse
    {
        [JsonPropertyName("results")] public GeocodingResult[]? Results { get; set; }
    }

    private class GeocodingResult
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("country")] public string? Country { get; set; }
        [JsonPropertyName("latitude")] public double Latitude { get; set; }
        [JsonPropertyName("longitude")] public double Longitude { get; set; }
        [JsonPropertyName("timezone")] public string? TimeZone { get; set; }
    }
}
