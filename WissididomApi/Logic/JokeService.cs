using System.Text.Json.Serialization;

namespace WissididomApi.Logic;

/// <summary>
/// Jokes from JokeAPI (https://jokeapi.dev), which needs no API key. Always requested in safe mode with
/// every content flag blacklisted, so only jokes suitable for any chat come back.
/// </summary>
public class JokeService(IHttpClientFactory httpClientFactory)
{
    public const string Service = "The joke service";
    public const string BaseUrl = "https://v2.jokeapi.dev/joke/";

    /// <summary>Allowed categories (lower case) and how JokeAPI spells them. "Dark" is left out on purpose.</summary>
    public static readonly IReadOnlyDictionary<string, string> Categories = new Dictionary<string, string>
    {
        ["any"] = "Any",
        ["misc"] = "Misc",
        ["programming"] = "Programming",
        ["pun"] = "Pun",
        ["spooky"] = "Spooky",
        ["christmas"] = "Christmas",
    };

    public async Task<string> GetJoke(string category, CancellationToken cancellationToken)
    {
        if (!Categories.TryGetValue(category, out var apiCategory))
            throw new ArgumentException($"Unknown category '{category}'. Categories: {string.Join(", ", Categories.Keys)}.");
        var url = $"{BaseUrl}{apiCategory}?safe-mode&blacklistFlags=nsfw,religious,political,racist,sexist,explicit";
        var joke = await ExternalJson.Get<JokeResponse>(httpClientFactory.CreateClient(ExternalJson.HttpClientName), url,
            Service, cancellationToken);
        var text = joke!.Error || joke.Safe == false ? null : joke.Type switch
        {
            "single" => ChatText.Clean(joke.Joke),
            "twopart" => $"{ChatText.Clean(joke.Setup)} … {ChatText.Clean(joke.Delivery)}",
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? throw new UpstreamUnavailableException(Service) : text;
    }

    private class JokeResponse
    {
        [JsonPropertyName("error")] public bool Error { get; set; }
        [JsonPropertyName("safe")] public bool? Safe { get; set; }
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("joke")] public string? Joke { get; set; }
        [JsonPropertyName("setup")] public string? Setup { get; set; }
        [JsonPropertyName("delivery")] public string? Delivery { get; set; }
    }
}
