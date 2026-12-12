using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/twitch")]
public partial class TwitchTopController(TwitchApi twitchApi) : ControllerBase
{
    private const int MaxCount = 10;
    private const int MaxGameLength = 100;

    /// <summary>The most watched live streams, overall or in one category.</summary>
    [HttpGet("top")]
    public async Task<IActionResult> Top([FromQuery] string? game, [FromQuery] string? language, [FromQuery] int count = 3)
    {
        if (count is < 1 or > MaxCount)
            return BadRequest($"count must be between 1 and {MaxCount}.");
        if (game?.Length > MaxGameLength)
            return BadRequest($"game must not be longer than {MaxGameLength} characters.");
        language = string.IsNullOrWhiteSpace(language) ? null : language.Trim().ToLowerInvariant();
        if (language is not null && !LanguageRegex().IsMatch(language))
            return BadRequest("language must be a two-letter language code like en or de, or 'other'.");

        string? gameId = null;
        string? gameName = null;
        if (!string.IsNullOrWhiteSpace(game))
        {
            var category = await twitchApi.FindCategory(game.Trim());
            if (category is null)
                return NotFound($"Category '{game.Trim()}' not found on Twitch.");
            gameId = category.Id;
            gameName = ChatText.Clean(category.Name ?? game.Trim());
        }

        var streams = await twitchApi.GetTopStreams(gameId, language, count);
        if (streams.Length == 0)
            return Ok(gameName is null ? "Nobody is streaming right now." : $"Nobody is streaming {gameName} right now.");

        var entries = streams.Select(s =>
        {
            var viewers = $"{s.ViewerCount.ToString("N0", CultureInfo.InvariantCulture)} {(s.ViewerCount == 1 ? "viewer" : "viewers")}";
            var name = ChatText.Clean(s.UserName ?? s.UserLogin);
            // Without a category the streams are in different ones, so name each stream's category
            return gameName is null && !string.IsNullOrWhiteSpace(s.GameName)
                ? $"{name} ({viewers}, {ChatText.Clean(s.GameName)})"
                : $"{name} ({viewers})";
        });
        var header = gameName is null ? "Top streams on Twitch" : $"Top {gameName} streams";
        return Ok(ChatText.Truncate($"{header}: {string.Join(", ", entries)}", ChatText.TwitchMessageLimit));
    }

    [GeneratedRegex("^([a-z]{2}|other)$")]
    private static partial Regex LanguageRegex();
}
