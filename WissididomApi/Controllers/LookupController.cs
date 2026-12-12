using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

/// <summary>Look-ups in public reference services: dictionary, Wikipedia and YouTube.</summary>
[Route("api")]
public class LookupController(DictionaryService dictionary, WikipediaService wikipedia, YouTubeService youTube,
    TimeProvider timeProvider) : ControllerBase
{
    private const int MaxQueryLength = 100;

    [HttpGet("define")]
    public async Task<IActionResult> Define([FromQuery] string? word, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(word))
            return BadRequest("Please specify a word.");
        if (word.Length > MaxQueryLength)
            return BadRequest($"The word must not be longer than {MaxQueryLength} characters.");
        var definition = await dictionary.Define(word, cancellationToken);
        if (definition is null)
            return NotFound($"No definition found for '{word.Trim()}'.");
        var phonetic = definition.Phonetic is null ? "" : $" {definition.Phonetic}";
        var partOfSpeech = definition.PartOfSpeech is null ? "" : $" ({definition.PartOfSpeech})";
        return Ok(ChatText.Truncate($"{definition.Word}{phonetic}{partOfSpeech}: {definition.Text}", ChatText.TwitchMessageLimit));
    }

    [HttpGet("wikipedia")]
    public async Task<IActionResult> Wikipedia([FromQuery] string? query, [FromQuery] string? lang,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
            return BadRequest("Please specify a query.");
        if (query.Length > MaxQueryLength)
            return BadRequest($"The query must not be longer than {MaxQueryLength} characters.");
        lang = string.IsNullOrWhiteSpace(lang) ? "en" : lang.Trim().ToLowerInvariant();
        if (!WikipediaService.IsValidLanguage(lang))
            return BadRequest($"'{lang}' is not a valid Wikipedia language code, e.g. en or de.");
        var summary = await wikipedia.Find(query, lang, cancellationToken);
        if (summary is null)
            return NotFound($"No Wikipedia article found for '{query.Trim()}'.");
        if (summary.IsDisambiguation || summary.Extract.Length == 0)
            return Ok($"{summary.Title} may refer to several things: {summary.Url}");
        // Leave room for the link, which must never be cut off
        var extract = ChatText.Truncate(summary.Extract, ChatText.TwitchMessageLimit - summary.Url.Length - 1);
        return Ok($"{extract} {summary.Url}");
    }

    /// <summary>The latest upload of a channel, or the latest video of a playlist.</summary>
    [HttpGet("youtube/latest")]
    public async Task<IActionResult> YouTubeLatest([FromQuery] string? channelId, [FromQuery] string? playlistId,
        [FromQuery] string? type, [FromQuery] string? order, CancellationToken cancellationToken)
    {
        channelId = channelId?.Trim();
        playlistId = playlistId?.Trim();
        if (string.IsNullOrEmpty(channelId) == string.IsNullOrEmpty(playlistId))
            return BadRequest("Please specify either channelId (starts with UC) or playlistId.");

        YouTubeService.Video? video;
        string prefix;
        if (!string.IsNullOrEmpty(playlistId))
        {
            if (!string.IsNullOrWhiteSpace(type))
                return BadRequest("type only works with channelId. For playlists, use order=newest or order=first.");
            if (!YouTubeService.IsValidPlaylistId(playlistId))
                return BadRequest($"'{playlistId}' is not a YouTube playlist id.");
            order = string.IsNullOrWhiteSpace(order) ? "newest" : order.Trim().ToLowerInvariant();
            YouTubeService.PlaylistOrder? playlistOrder = order switch
            {
                "newest" => YouTubeService.PlaylistOrder.Newest,
                "first" => YouTubeService.PlaylistOrder.First,
                _ => null,
            };
            if (playlistOrder is null)
                return BadRequest("order must be 'newest' or 'first'.");
            video = await youTube.GetLatestInPlaylist(playlistId, playlistOrder.Value, cancellationToken);
            if (video is null)
                return NotFound("Playlist not found, private, or empty.");
            prefix = playlistOrder == YouTubeService.PlaylistOrder.First ? "First in" : "Newest in";
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(order))
                return BadRequest("order only works with playlistId.");
            if (!YouTubeService.IsValidChannelId(channelId!))
                return BadRequest("channelId must be the channel's id: UC followed by 22 characters.");
            type = string.IsNullOrWhiteSpace(type) ? "videos" : type.Trim().ToLowerInvariant();
            YouTubeService.VideoType? videoType = type switch
            {
                "videos" => YouTubeService.VideoType.Videos,
                "shorts" => YouTubeService.VideoType.Shorts,
                "all" => YouTubeService.VideoType.All,
                _ => null,
            };
            if (videoType is null)
                return BadRequest("type must be 'videos', 'shorts' or 'all'.");
            video = await youTube.GetLatest(channelId!, videoType.Value, cancellationToken);
            if (video is null)
                return NotFound("Channel not found, or it has no uploads of that type.");
            prefix = "Latest from";
        }

        var age = video.Published is null ? "" : $" ({Ago(timeProvider.GetUtcNow() - video.Published.Value)})";
        return Ok($"{prefix} {video.Source}: {video.Title}{age} {video.Url}");
    }

    private static string Ago(TimeSpan span) =>
        span < TimeSpan.FromMinutes(1)
            ? "just now"
            : Humanizer.TimeSpanHumanizeExtensions.Humanize(span.Duration(), 1, System.Globalization.CultureInfo.InvariantCulture,
                maxUnit: Humanizer.TimeUnit.Year, minUnit: Humanizer.TimeUnit.Minute) + " ago";
}
