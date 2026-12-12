using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchClip
{
    [JsonPropertyName("url")]
    public string? Url { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("creator_name")]
    public string? CreatorName { get; set; }
    [JsonPropertyName("view_count")]
    public int ViewCount { get; set; }
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; set; }
}
