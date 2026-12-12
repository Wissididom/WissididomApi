using System.Text.Json.Serialization;

namespace WissididomApi.Logic;

/// <summary>
/// Exchange rates from Frankfurter (https://frankfurter.dev), which republishes the European Central
/// Bank's daily reference rates and needs no API key. Rates are refreshed at most once an hour. If a
/// refresh fails, the last known rates keep being used for up to three days.
/// </summary>
public class CurrencyService(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
{
    public const string HttpClientName = "frankfurter";
    public const string Service = "The currency service";
    public const string RatesUrl = "https://api.frankfurter.dev/v1/latest?base=EUR";

    private static readonly TimeSpan RefreshAfter = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxStaleness = TimeSpan.FromDays(3);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private Rates? _rates;
    private DateTimeOffset _nextRefresh = DateTimeOffset.MinValue;

    /// <param name="EurRates">Units of each currency per 1 EUR, including EUR itself.</param>
    public record Rates(IReadOnlyDictionary<string, decimal> EurRates, string Date, DateTimeOffset FetchedAt);

    public async Task<Rates> GetRates(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (_rates is not null && now < _nextRefresh)
            return _rates;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_rates is not null && now < _nextRefresh)
                return _rates;
            try
            {
                var response = await ExternalJson.Get<FrankfurterResponse>(httpClientFactory.CreateClient(HttpClientName), RatesUrl, Service, cancellationToken);
                if (response.Rates is null || response.Rates.Count == 0)
                    throw new UpstreamUnavailableException(Service);
                var rates = new Dictionary<string, decimal>(response.Rates, StringComparer.OrdinalIgnoreCase) { ["EUR"] = 1m };
                _rates = new Rates(rates, response.Date ?? "", now);
                _nextRefresh = now + RefreshAfter;
            }
            catch (UpstreamUnavailableException) when (_rates is not null && now - _rates.FetchedAt < MaxStaleness)
            {
                // Keep serving the last known rates; ECB rates only change once a day anyway
                _nextRefresh = now + RetryAfterFailure;
            }
            return _rates;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <exception cref="ArgumentException">Unknown currency.</exception>
    public async Task<decimal> Convert(decimal amount, string from, string to, CancellationToken cancellationToken)
    {
        var rates = await GetRates(cancellationToken);
        if (!rates.EurRates.TryGetValue(from, out var fromRate))
            throw new ArgumentException($"Unknown currency '{from}'. Supported: {string.Join(", ", rates.EurRates.Keys.Order())}.");
        if (!rates.EurRates.TryGetValue(to, out var toRate))
            throw new ArgumentException($"Unknown currency '{to}'. Supported: {string.Join(", ", rates.EurRates.Keys.Order())}.");
        return amount / fromRate * toRate;
    }

    private class FrankfurterResponse
    {
        [JsonPropertyName("date")] public string? Date { get; set; }
        [JsonPropertyName("rates")] public Dictionary<string, decimal>? Rates { get; set; }
    }
}
