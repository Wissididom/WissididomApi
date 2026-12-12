using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class TwitchSchedule
{
    [JsonPropertyName("segments")]
    public TwitchScheduleSegment[]? Segments { get; set; }
    [JsonPropertyName("broadcaster_name")]
    public string? BroadcasterName { get; set; }
    [JsonPropertyName("vacation")]
    public TwitchScheduleVacation? Vacation { get; set; }
}

public class TwitchScheduleSegment
{
    [JsonPropertyName("start_time")]
    public DateTimeOffset StartTime { get; set; }
    [JsonPropertyName("end_time")]
    public DateTimeOffset? EndTime { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("canceled_until")]
    public DateTimeOffset? CanceledUntil { get; set; }
    [JsonPropertyName("category")]
    public TwitchScheduleCategory? Category { get; set; }
}

public class TwitchScheduleCategory
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public class TwitchScheduleVacation
{
    [JsonPropertyName("start_time")]
    public DateTimeOffset StartTime { get; set; }
    [JsonPropertyName("end_time")]
    public DateTimeOffset EndTime { get; set; }
}
