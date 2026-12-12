using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>Public holidays from Nager.Date (https://date.nager.at), which needs no API key.</summary>
public class HolidayService(IHttpClientFactory httpClientFactory, IMemoryCache cache, TimeProvider timeProvider)
{
    public const string Service = "The holiday service";
    public const string BaseUrl = "https://date.nager.at/api/v3/";

    public record Country(string Code, string Name);

    /// <param name="Date">The holiday's date.</param>
    /// <param name="Name">English name.</param>
    /// <param name="LocalName">Name in the country's language.</param>
    /// <param name="Regions">Region codes like DE-BY if it is only a holiday in some regions, otherwise null.</param>
    public record Holiday(DateOnly Date, string Name, string LocalName, string[]? Regions);

    /// <summary>Finds a supported country by ISO code ("DE") or English name ("Germany"). Returns null if unsupported.</summary>
    public async Task<Country?> FindCountry(string codeOrName, CancellationToken cancellationToken)
    {
        var countries = await Get<CountryData[]>("AvailableCountries", "holidays:countries", TimeSpan.FromDays(1), cancellationToken);
        var wanted = codeOrName.Trim();
        var match = countries.FirstOrDefault(c => string.Equals(c.CountryCode, wanted, StringComparison.OrdinalIgnoreCase))
                    ?? countries.FirstOrDefault(c => string.Equals(c.Name, wanted, StringComparison.OrdinalIgnoreCase));
        return match?.CountryCode is null ? null : new Country(match.CountryCode, ChatText.Clean(match.Name ?? match.CountryCode));
    }

    /// <summary>Upcoming public holidays (today included), optionally only those that apply in a region.</summary>
    public async Task<Holiday[]> GetUpcoming(Country country, string? region, CancellationToken cancellationToken)
    {
        // Only codes from Nager.Date's own country list get here, so the path can't be manipulated
        var holidays = await Get<HolidayData[]>($"NextPublicHolidays/{country.Code}", $"holidays:next:{country.Code}",
            TimeSpan.FromHours(1), cancellationToken);
        var today = Today();
        return holidays
            .Where(h => h.Name is not null && (h.Types is null || h.Types.Contains("Public")))
            .Select(h => (Data: h, Valid: DateOnly.TryParseExact(h.Date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var date), Date: date))
            .Where(x => x.Valid) // skip malformed entries instead of failing
            .Select(x => new Holiday(x.Date, ChatText.Clean(x.Data.Name), ChatText.Clean(x.Data.LocalName ?? x.Data.Name),
                x.Data.Global ? null : x.Data.Counties))
            .Where(h => h.Date >= today)
            .Where(h => region is null || h.Regions is null || h.Regions.Contains(region, StringComparer.OrdinalIgnoreCase))
            .OrderBy(h => h.Date)
            .ToArray();
    }

    public DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private async Task<T> Get<T>(string path, string cacheKey, TimeSpan ttl, CancellationToken cancellationToken) where T : class
    {
        if (cache.TryGetValue(cacheKey, out T? cached) && cached is not null)
            return cached;
        var value = (await ExternalJson.Get<T>(httpClientFactory.CreateClient(ExternalJson.HttpClientName), BaseUrl + path,
            Service, cancellationToken))!;
        cache.Set(cacheKey, value, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl, Size = 1 });
        return value;
    }

    private class CountryData
    {
        [JsonPropertyName("countryCode")] public string? CountryCode { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
    }

    private class HolidayData
    {
        [JsonPropertyName("date")] public string? Date { get; set; }
        [JsonPropertyName("localName")] public string? LocalName { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("global")] public bool Global { get; set; }
        [JsonPropertyName("counties")] public string[]? Counties { get; set; }
        [JsonPropertyName("types")] public string[]? Types { get; set; }
    }
}
