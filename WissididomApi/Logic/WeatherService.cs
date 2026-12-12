using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>Current weather from Open-Meteo (https://open-meteo.com), which needs no API key.</summary>
public class WeatherService(IHttpClientFactory httpClientFactory, IMemoryCache cache)
{
    public const string HttpClientName = "open-meteo";
    public const string Service = "The weather service";
    public const string GeocodingUrl = "https://geocoding-api.open-meteo.com/v1/search";
    public const string ForecastUrl = "https://api.open-meteo.com/v1/forecast";

    public record Location(string Name, string? Country, double Latitude, double Longitude);

    public record Report(Location Location, double Temperature, double ApparentTemperature, int Humidity,
        double WindSpeed, int WeatherCode, bool Imperial);

    /// <summary>Returns the current weather, or null if the location can't be found.</summary>
    public async Task<Report?> GetCurrentWeather(string location, bool imperial, CancellationToken cancellationToken)
    {
        var place = await Geocode(location.Trim(), cancellationToken);
        if (place is null)
            return null;

        var key = $"weather:{place.Latitude}:{place.Longitude}:{imperial}";
        if (cache.TryGetValue(key, out Report? cached))
            return cached;

        var url = QueryHelpers.AddQueryString(ForecastUrl, new Dictionary<string, string?>
        {
            ["latitude"] = place.Latitude.ToString(CultureInfo.InvariantCulture),
            ["longitude"] = place.Longitude.ToString(CultureInfo.InvariantCulture),
            ["current"] = "temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m",
            ["temperature_unit"] = imperial ? "fahrenheit" : "celsius",
            ["wind_speed_unit"] = imperial ? "mph" : "kmh",
        });
        var forecast = await ExternalJson.Get<ForecastResponse>(httpClientFactory.CreateClient(HttpClientName), url, Service, cancellationToken);
        var current = forecast.Current ?? throw new UpstreamUnavailableException(Service);
        var report = new Report(place, current.Temperature, current.ApparentTemperature, current.Humidity,
            current.WindSpeed, current.WeatherCode, imperial);
        cache.Set(key, report, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10), Size = 1 });
        return report;
    }

    private async Task<Location?> Geocode(string name, CancellationToken cancellationToken)
    {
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
        var response = await ExternalJson.Get<GeocodingResponse>(httpClientFactory.CreateClient(HttpClientName), url, Service, cancellationToken);
        var result = response.Results?.FirstOrDefault();
        var location = result?.Name is null ? null : new Location(result.Name, result.Country, result.Latitude, result.Longitude);
        cache.Set(key, location, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1), Size = 1 });
        return location;
    }

    /// <summary>Text for a WMO weather interpretation code, as used by Open-Meteo.</summary>
    public static string Describe(int code) => code switch
    {
        0 => "clear sky",
        1 => "mainly clear",
        2 => "partly cloudy",
        3 => "overcast",
        45 => "fog",
        48 => "freezing fog",
        51 => "light drizzle",
        53 => "drizzle",
        55 => "heavy drizzle",
        56 or 57 => "freezing drizzle",
        61 => "light rain",
        63 => "rain",
        65 => "heavy rain",
        66 or 67 => "freezing rain",
        71 => "light snow",
        73 => "snow",
        75 => "heavy snow",
        77 => "snow grains",
        80 => "light rain showers",
        81 => "rain showers",
        82 => "violent rain showers",
        85 => "light snow showers",
        86 => "heavy snow showers",
        95 => "thunderstorm",
        96 or 99 => "thunderstorm with hail",
        _ => "unknown conditions",
    };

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
    }

    private class ForecastResponse
    {
        [JsonPropertyName("current")] public CurrentWeather? Current { get; set; }
    }

    private class CurrentWeather
    {
        [JsonPropertyName("temperature_2m")] public double Temperature { get; set; }
        [JsonPropertyName("apparent_temperature")] public double ApparentTemperature { get; set; }
        [JsonPropertyName("relative_humidity_2m")] public int Humidity { get; set; }
        [JsonPropertyName("wind_speed_10m")] public double WindSpeed { get; set; }
        [JsonPropertyName("weather_code")] public int WeatherCode { get; set; }
    }
}
