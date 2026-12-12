using WissididomApi.JsonModels.Twitch;

namespace WissididomApi.Logic;

public partial class TwitchApi
{
    /// <summary>
    /// Finds a category by its exact name (ignoring case), falling back to Twitch's category search.
    /// Returns null if nothing matches.
    /// </summary>
    public Task<TwitchGame?> FindCategory(string name) =>
        Cached($"category:{name.ToLowerInvariant()}", TimeSpan.FromDays(1), async () =>
            (await GetHelix<TwitchGame[]>("games", Param("name", name)))?.FirstOrDefault(g => g.Id is not null)
            ?? (await GetHelix<TwitchGame[]>("search/categories", Param("query", name), Param("first", "1")))?.FirstOrDefault(g => g.Id is not null));

    /// <summary>The most watched live streams, optionally in one category and language.</summary>
    public async Task<TwitchStream[]> GetTopStreams(string? gameId, string? language, int count)
    {
        var query = new List<KeyValuePair<string, string?>> { Param("type", "live"), Param("first", count.ToString()) };
        if (gameId is not null)
            query.Add(Param("game_id", gameId));
        if (language is not null)
            query.Add(Param("language", language));
        return await Cached($"top:{gameId}:{language}:{count}", TimeSpan.FromSeconds(60), () =>
            GetHelix<TwitchStream[]>("streams", query.ToArray())) ?? [];
    }
}
