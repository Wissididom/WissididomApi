using WissididomApi.JsonModels.Twitch;

namespace WissididomApi.Logic;

public partial class TwitchApi
{
    /// <summary>Twitch accepts at most 100 user ids per GET /streams request.</summary>
    private const int MaxIdsPerRequest = 100;

    /// <summary>The teams a broadcaster belongs to (without members).</summary>
    public async Task<TwitchTeam[]> GetChannelTeams(string broadcasterId) =>
        await Cached($"channel-teams:{broadcasterId}", TimeSpan.FromHours(1), () =>
            GetHelix<TwitchTeam[]>("teams/channel", Param("broadcaster_id", broadcasterId))) ?? [];

    /// <summary>A team with its members, by id or by name. Returns null if it doesn't exist.</summary>
    public Task<TwitchTeam?> GetTeam(string? id = null, string? name = null) =>
        Cached($"team:{id}:{name?.ToLowerInvariant()}", TimeSpan.FromHours(1), async () =>
            (await GetHelix<TwitchTeam[]>("teams", id is not null ? Param("id", id) : Param("name", name!)))?.FirstOrDefault());

    /// <summary>The live streams of the given users, in batches of 100.</summary>
    public async Task<TwitchStream[]> GetStreams(IReadOnlyList<string> userIds)
    {
        var streams = new List<TwitchStream>();
        foreach (var batch in userIds.Distinct().Chunk(MaxIdsPerRequest))
        {
            var key = $"streams:{string.Join(',', batch.Order(StringComparer.Ordinal))}";
            var result = await Cached(key, TimeSpan.FromSeconds(30), () =>
                GetHelix<TwitchStream[]>("streams",
                    batch.Select(id => Param("user_id", id)).Append(Param("first", MaxIdsPerRequest.ToString())).ToArray()));
            streams.AddRange((result ?? []).Where(s => s.Type == "live"));
        }
        return streams.ToArray();
    }
}
