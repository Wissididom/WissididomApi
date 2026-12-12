using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>World records from the speedrun.com API (https://github.com/speedruncomorg/api), which needs no API key.</summary>
public class SpeedrunService(IHttpClientFactory httpClientFactory, IMemoryCache cache)
{
    public const string Service = "speedrun.com";
    public const string BaseUrl = "https://www.speedrun.com/api/v1/";

    public record Game(string Id, string Name, Category[] Categories);

    public record Category(string Id, string Name);

    public record Record(string Game, string Category, double Seconds, string[] Players, string? Date, string? Url);

    /// <summary>Returns the game, or null if it doesn't exist.</summary>
    public async Task<Game?> FindGame(string query, CancellationToken cancellationToken)
    {
        query = query.Trim();
        var key = $"speedrun:game:{query.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out Game? cached))
            return cached;

        // An abbreviation ("sm64") or id can be looked up directly; otherwise search by name
        var game = await Get<SingleResponse<GameData>>($"games/{Uri.EscapeDataString(query)}", cancellationToken, notFoundAsNull: true);
        var data = game?.Data;
        if (data is null)
        {
            var search = await Get<ListResponse<GameData>>(
                QueryHelpers.AddQueryString("games", new Dictionary<string, string?> { ["name"] = query, ["max"] = "1" }),
                cancellationToken);
            data = search?.Data?.FirstOrDefault();
        }

        Game? result = null;
        if (data?.Id is not null)
        {
            var categories = await Get<ListResponse<CategoryData>>($"games/{Uri.EscapeDataString(data.Id)}/categories", cancellationToken);
            result = new Game(data.Id, ChatText.Clean(data.Names?.International ?? query),
                (categories?.Data ?? [])
                    .Where(c => c.Type == "per-game" && c.Id is not null && c.Name is not null)
                    .Select(c => new Category(c.Id!, ChatText.Clean(c.Name)))
                    .ToArray());
        }
        cache.Set(key, result, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6), Size = 1 });
        return result;
    }

    /// <summary>Finds a category by name: exact match first, then ignoring punctuation, then by prefix.</summary>
    public static Category? FindCategory(Game game, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return game.Categories.FirstOrDefault();
        static string Simplify(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        var wanted = name.Trim();
        return game.Categories.FirstOrDefault(c => string.Equals(c.Name, wanted, StringComparison.OrdinalIgnoreCase))
               ?? game.Categories.FirstOrDefault(c => Simplify(c.Name) == Simplify(wanted))
               ?? game.Categories.FirstOrDefault(c => Simplify(c.Name).StartsWith(Simplify(wanted)) && Simplify(wanted).Length > 0);
    }

    /// <summary>Returns the current world record, or null if the category has no runs yet.</summary>
    public async Task<Record?> GetWorldRecord(Game game, Category category, CancellationToken cancellationToken)
    {
        var key = $"speedrun:wr:{game.Id}:{category.Id}";
        if (cache.TryGetValue(key, out Record? cached))
            return cached;
        var board = await Get<SingleResponse<LeaderboardData>>(
            $"leaderboards/{Uri.EscapeDataString(game.Id)}/category/{Uri.EscapeDataString(category.Id)}?top=1&embed=players",
            cancellationToken);
        var run = board?.Data?.Runs?.FirstOrDefault(r => r.Place == 1)?.Run;
        Record? record = null;
        if (run?.Times is not null)
        {
            var players = (board!.Data!.Players?.Data ?? [])
                .Select(p => ChatText.Clean(p.Names?.International ?? p.Name))
                .Where(n => n.Length > 0)
                .ToArray();
            record = new Record(game.Name, category.Name, run.Times.PrimarySeconds, players, run.Date, run.Weblink);
        }
        cache.Set(key, record, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10), Size = 1 });
        return record;
    }

    /// <summary>Formats a run time like 1:02:03.456 or 24:44.083.</summary>
    public static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);
        var text = time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time:mm\\:ss}"
            : $"{(int)time.TotalMinutes}:{time:ss}";
        return time.Milliseconds == 0 ? text : $"{text}.{time.Milliseconds:000}";
    }

    private Task<T?> Get<T>(string path, CancellationToken cancellationToken, bool notFoundAsNull = false) where T : class =>
        ExternalJson.Get<T>(httpClientFactory.CreateClient(ExternalJson.HttpClientName), BaseUrl + path, Service,
            cancellationToken, notFoundAsNull);

    private class SingleResponse<T>
    {
        [JsonPropertyName("data")] public T? Data { get; set; }
    }

    private class ListResponse<T>
    {
        [JsonPropertyName("data")] public T[]? Data { get; set; }
    }

    private class GameData
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("names")] public Names? Names { get; set; }
    }

    private class Names
    {
        [JsonPropertyName("international")] public string? International { get; set; }
    }

    private class CategoryData
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("type")] public string? Type { get; set; }
    }

    private class LeaderboardData
    {
        [JsonPropertyName("runs")] public PlacedRun[]? Runs { get; set; }
        [JsonPropertyName("players")] public ListResponse<PlayerData>? Players { get; set; }
    }

    private class PlacedRun
    {
        [JsonPropertyName("place")] public int Place { get; set; }
        [JsonPropertyName("run")] public RunData? Run { get; set; }
    }

    private class RunData
    {
        [JsonPropertyName("weblink")] public string? Weblink { get; set; }
        [JsonPropertyName("date")] public string? Date { get; set; }
        [JsonPropertyName("times")] public Times? Times { get; set; }
    }

    private class Times
    {
        [JsonPropertyName("primary_t")] public double PrimarySeconds { get; set; }
    }

    private class PlayerData
    {
        [JsonPropertyName("names")] public Names? Names { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
    }
}
