using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchStream
{
    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }
    [JsonPropertyName("user_login")]
    public string? UserLogin { get; set; }
    [JsonPropertyName("user_name")]
    public string? UserName { get; set; }
    [JsonPropertyName("game_name")]
    public string? GameName { get; set; }
    [JsonPropertyName("type")]
    public string? Type { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("viewer_count")]
    public int ViewerCount { get; set; }
    [JsonPropertyName("started_at")]
    public DateTimeOffset? StartedAt { get; set; }
}
