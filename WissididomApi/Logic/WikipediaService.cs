using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>Article summaries from Wikipedia's REST API, which needs no API key.</summary>
public partial class WikipediaService(IHttpClientFactory httpClientFactory, IMemoryCache cache)
{
    public const string Service = "Wikipedia";

    public record Summary(string Title, string Extract, string Url, bool IsDisambiguation);

    /// <summary>
    /// Language codes are restricted to this pattern because they become part of the host name
    /// ({lang}.wikipedia.org), so user input can never point the request at another host.
    /// </summary>
    public static bool IsValidLanguage(string lang) => LanguageRegex().IsMatch(lang);

    /// <summary>Searches for the best matching article and returns its summary, or null if nothing matches.</summary>
    public async Task<Summary?> Find(string query, string lang, CancellationToken cancellationToken)
    {
        if (!IsValidLanguage(lang))
            throw new ArgumentException($"'{lang}' is not a valid Wikipedia language code.");
        query = query.Trim();
        var key = $"wikipedia:{lang}:{query.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out Summary? cached))
            return cached;

        var client = httpClientFactory.CreateClient(ExternalJson.HttpClientName);
        var host = $"https://{lang}.wikipedia.org";
        var search = await ExternalJson.Get<SearchResponse>(client,
            QueryHelpers.AddQueryString($"{host}/w/rest.php/v1/search/page", new Dictionary<string, string?> { ["q"] = query, ["limit"] = "1" }),
            Service, cancellationToken);
        var page = search!.Pages?.FirstOrDefault();

        Summary? result = null;
        if (page?.Key is not null)
        {
            var summary = await ExternalJson.Get<SummaryResponse>(client,
                $"{host}/api/rest_v1/page/summary/{Uri.EscapeDataString(page.Key)}", Service, cancellationToken, notFoundAsNull: true);
            if (summary?.Title is not null)
            {
                result = new Summary(ChatText.Clean(summary.Title), ChatText.Clean(summary.Extract),
                    summary.ContentUrls?.Desktop?.Page ?? $"https://{lang}.wikipedia.org/wiki/{Uri.EscapeDataString(page.Key)}",
                    summary.Type == "disambiguation");
            }
        }
        cache.Set(key, result, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6), Size = 1 });
        return result;
    }

    [GeneratedRegex("^[a-z]{2,3}(-[a-z]{2,8})?$")]
    private static partial Regex LanguageRegex();

    private class SearchResponse
    {
        [JsonPropertyName("pages")] public SearchPage[]? Pages { get; set; }
    }

    private class SearchPage
    {
        [JsonPropertyName("key")] public string? Key { get; set; }
    }

    private class SummaryResponse
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("title")] public string? Title { get; set; }
        [JsonPropertyName("extract")] public string? Extract { get; set; }
        [JsonPropertyName("content_urls")] public ContentUrls? ContentUrls { get; set; }
    }

    private class ContentUrls
    {
        [JsonPropertyName("desktop")] public PageUrl? Desktop { get; set; }
    }

    private class PageUrl
    {
        [JsonPropertyName("page")] public string? Page { get; set; }
    }
}
