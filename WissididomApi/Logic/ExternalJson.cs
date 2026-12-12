using System.Net;
using System.Text.Json;

namespace WissididomApi.Logic;

/// <summary>
/// Requests to third-party services. Any network error, timeout, unexpected status or malformed body
/// becomes an <see cref="UpstreamUnavailableException"/>, which the API answers with 503, so a broken
/// service only affects its own endpoints.
/// </summary>
public static class ExternalJson
{
    /// <summary>Named HttpClient for all third-party services (5 second timeout, see Program).</summary>
    public const string HttpClientName = "external";

    /// <summary>Response bodies larger than this are treated as broken.</summary>
    public const int MaxResponseBytes = 2 * 1024 * 1024;

    /// <summary>GETs and deserializes JSON. With <paramref name="notFoundAsNull"/>, a 404 returns null.</summary>
    public static async Task<T?> Get<T>(HttpClient client, string url, string service, CancellationToken cancellationToken,
        bool notFoundAsNull = false) where T : class
    {
        var body = await GetString(client, url, service, cancellationToken, notFoundAsNull);
        if (body is null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<T>(body) ?? throw new UpstreamUnavailableException(service);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            throw new UpstreamUnavailableException(service, e);
        }
    }

    /// <summary>GETs a text body. With <paramref name="notFoundAsNull"/>, a 404 returns null.</summary>
    public static async Task<string?> GetString(HttpClient client, string url, string service,
        CancellationToken cancellationToken, bool notFoundAsNull = false)
    {
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (notFoundAsNull && response.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxResponseBytes)
                throw new UpstreamUnavailableException(service);
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var limited = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (limited.Length + read > MaxResponseBytes)
                    throw new UpstreamUnavailableException(service);
                limited.Write(buffer, 0, read);
            }
            return System.Text.Encoding.UTF8.GetString(limited.GetBuffer(), 0, (int)limited.Length);
        }
        catch (Exception e) when (e is HttpRequestException or IOException ||
                                  e is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new UpstreamUnavailableException(service, e);
        }
    }
}
