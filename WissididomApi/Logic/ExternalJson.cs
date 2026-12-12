using System.Text.Json;

namespace WissididomApi.Logic;

public static class ExternalJson
{
    /// <summary>
    /// GETs and deserializes JSON from a third-party service. Any network error, timeout, non-success
    /// status or malformed body becomes an <see cref="UpstreamUnavailableException"/>, which the API
    /// answers with 503 instead of crashing.
    /// </summary>
    public static async Task<T> Get<T>(HttpClient client, string url, string service, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new UpstreamUnavailableException(service);
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                   ?? throw new UpstreamUnavailableException(service);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException ||
                                  e is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new UpstreamUnavailableException(service, e);
        }
    }
}
