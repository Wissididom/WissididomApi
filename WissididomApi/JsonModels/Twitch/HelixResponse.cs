using System.Text.Json.Serialization;

namespace WissididomApi.JsonModels.Twitch;

public class HelixResponse<T>
{
    [JsonPropertyName("data")]
    public T? Data { get; set; }
}
