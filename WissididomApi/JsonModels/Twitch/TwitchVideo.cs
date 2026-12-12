using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchVideo
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; set; }
    /// <summary>Twitch's duration format, e.g. "3h2m1s".</summary>
    [JsonPropertyName("duration")]
    public string? Duration { get; set; }
    [JsonPropertyName("url")]
    public string? Url { get; set; }
}
