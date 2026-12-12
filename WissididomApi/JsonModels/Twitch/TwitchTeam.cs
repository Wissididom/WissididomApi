using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchTeam
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
    [JsonPropertyName("team_name")]
    public string? TeamName { get; set; }
    [JsonPropertyName("team_display_name")]
    public string? TeamDisplayName { get; set; }
    /// <summary>Only filled by GET /teams, not by GET /teams/channel.</summary>
    [JsonPropertyName("users")]
    public TwitchTeamMember[]? Users { get; set; }
}

public class TwitchTeamMember
{
    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }
    [JsonPropertyName("user_login")]
    public string? UserLogin { get; set; }
    [JsonPropertyName("user_name")]
    public string? UserName { get; set; }
}
