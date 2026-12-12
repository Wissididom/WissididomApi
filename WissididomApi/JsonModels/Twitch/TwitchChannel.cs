using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchChannel
{
    [JsonPropertyName("broadcaster_id")]
    public string? BroadcasterId { get; set; }
    [JsonPropertyName("broadcaster_login")]
    public string? BroadcasterLogin { get; set; }
    [JsonPropertyName("broadcaster_name")]
    public string? BroadcasterName { get; set; }
    [JsonPropertyName("game_name")]
    public string? GameName { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
}
