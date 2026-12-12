using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

/// <summary>A Twitch category (game).</summary>
public class TwitchGame
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}
