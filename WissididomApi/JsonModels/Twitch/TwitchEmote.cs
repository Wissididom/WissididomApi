using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchEmote
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    [JsonPropertyName("emote_type")]
    public string? EmoteType { get; set; }
    [JsonPropertyName("tier")]
    public string? Tier { get; set; }
}
