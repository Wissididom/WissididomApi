using System.Globalization;
using Humanizer;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.JsonModels.Twitch;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class TwitchController(TwitchApi twitchApi, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet("uptime")]
    public async Task<IActionResult> Uptime([FromQuery] string? channel, [FromQuery] int precision = 3)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        var stream = await twitchApi.GetStream(user.Id!);
        if (stream?.StartedAt is null)
            return Ok($"{user.DisplayName} is offline.");
        var uptime = timeProvider.GetUtcNow() - stream.StartedAt.Value;
        return Ok($"{user.DisplayName} has been live for {Humanize(uptime, precision)}.");
    }

    [HttpGet("viewers")]
    public async Task<IActionResult> Viewers([FromQuery] string? channel)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        var stream = await twitchApi.GetStream(user.Id!);
        if (stream is null)
            return Ok($"{user.DisplayName} is offline.");
        var viewers = stream.ViewerCount.ToString("N0", CultureInfo.InvariantCulture);
        return Ok($"{user.DisplayName} is live with {viewers} {(stream.ViewerCount == 1 ? "viewer" : "viewers")}.");
    }

    /// <summary>When the channel was last live, based on its latest past broadcast (VOD).</summary>
    [HttpGet("lastseen")]
    public async Task<IActionResult> LastSeen([FromQuery] string? channel, [FromQuery] int precision = 2)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        if (await twitchApi.GetStream(user.Id!) is not null)
            return Ok($"{user.DisplayName} is live right now!");
        var broadcast = await twitchApi.GetLatestBroadcast(user.Id!);
        if (broadcast?.CreatedAt is null)
            return Ok($"{user.DisplayName} has no recent past broadcasts.");
        var ended = broadcast.CreatedAt.Value + (TwitchApi.ParseDuration(broadcast.Duration) ?? TimeSpan.Zero);
        var title = string.IsNullOrWhiteSpace(broadcast.Title) ? "" : $": {ChatText.Clean(broadcast.Title)}";
        return Ok($"{user.DisplayName} was last live {Humanize(timeProvider.GetUtcNow() - ended, precision)} ago{title}");
    }

    [HttpGet("accountage")]
    public async Task<IActionResult> AccountAge([FromQuery] string? user, [FromQuery] int precision = 3)
    {
        var (twitchUser, error) = await ResolveUser(user, nameof(user));
        if (twitchUser is null) return error!;
        if (twitchUser.CreatedAt is null)
            return Ok($"{twitchUser.DisplayName}'s creation date is unknown.");
        var created = new DateTimeOffset(DateTime.SpecifyKind(twitchUser.CreatedAt.Value, DateTimeKind.Utc));
        var age = timeProvider.GetUtcNow() - created;
        return Ok($"{twitchUser.DisplayName} created their account {Humanize(age, precision)} ago " +
                  $"({created.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}).");
    }

    [HttpGet("game")]
    public async Task<IActionResult> Game([FromQuery] string? channel)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        var info = await twitchApi.GetChannel(user.Id!);
        return Ok(string.IsNullOrWhiteSpace(info?.GameName) ? "No category set." : info.GameName);
    }

    [HttpGet("title")]
    public async Task<IActionResult> Title([FromQuery] string? channel)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        var info = await twitchApi.GetChannel(user.Id!);
        return Ok(string.IsNullOrWhiteSpace(info?.Title) ? "No title set." : info.Title);
    }

    [HttpGet("shoutout")]
    public async Task<IActionResult> Shoutout([FromQuery] string? channel)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        var info = await twitchApi.GetChannel(user.Id!);
        var game = string.IsNullOrWhiteSpace(info?.GameName) ? "" : $" They were last seen playing {info.GameName}.";
        return Ok($"Go check out {user.DisplayName} at https://twitch.tv/{user.Login}!{game}");
    }

    [HttpGet("schedule")]
    public async Task<IActionResult> Schedule([FromQuery] string? channel, [FromQuery] string? timeZone,
        [FromQuery] string? culture, [FromQuery] string? format)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        CultureInfo cultureInfo;
        TimeZoneInfo zone;
        try
        {
            cultureInfo = DateTimeHelper.ResolveCulture(culture);
            zone = DateTimeHelper.ResolveTimeZone(timeZone);
        }
        catch (ArgumentException e)
        {
            return BadRequest(e.Message);
        }

        var now = timeProvider.GetUtcNow();
        var schedule = await twitchApi.GetSchedule(user.Id!);
        string Format(DateTimeOffset value) =>
            $"{DateTimeHelper.Format(TimeZoneInfo.ConvertTime(value, zone), format ?? "f", cultureInfo)} ({zone.Id})";

        if (schedule?.Vacation is { } vacation && vacation.StartTime <= now && vacation.EndTime > now)
            return Ok($"{user.DisplayName} is on vacation until {Format(vacation.EndTime)}.");

        var next = schedule?.Segments?
            .Where(s => s.CanceledUntil is null && (s.EndTime ?? s.StartTime) > now)
            .OrderBy(s => s.StartTime)
            .FirstOrDefault();
        if (next is null)
            return Ok($"{user.DisplayName} has no upcoming streams scheduled.");

        var what = string.Join(" - ", new[] { next.Title, next.Category?.Name }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (what.Length > 0) what = $": {what}";
        if (next.StartTime <= now)
            return Ok($"{user.DisplayName}'s scheduled stream started at {Format(next.StartTime)}{what}");
        return Ok($"{user.DisplayName}'s next stream is on {Format(next.StartTime)}, " +
                  $"in {Humanize(next.StartTime - now, 2)}{what}");
    }

    [HttpGet("clip")]
    public async Task<IActionResult> Clip([FromQuery] string? channel, [FromQuery] string? mode)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        mode = string.IsNullOrWhiteSpace(mode) ? "random" : mode.Trim().ToLowerInvariant();
        if (mode is not ("random" or "top"))
            return BadRequest("mode must be 'random' or 'top'.");
        var clips = await twitchApi.GetClips(user.Id!);
        if (clips.Length == 0)
            return Ok($"{user.DisplayName} has no clips yet.");
        var clip = mode == "top" ? clips.MaxBy(c => c.ViewCount)! : clips[Random.Shared.Next(clips.Length)];
        return Ok($"{clip.Title} (clipped by {clip.CreatorName}, {clip.ViewCount} views): {clip.Url}");
    }

    [HttpGet("emotes")]
    public async Task<IActionResult> Emotes([FromQuery] string? channel)
    {
        var (user, error) = await ResolveUser(channel, nameof(channel));
        if (user is null) return error!;
        var emotes = await twitchApi.GetChannelEmotes(user.Id!);
        var names = emotes.Select(e => e.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToArray();
        return Ok(names.Length == 0 ? $"{user.DisplayName} has no channel emotes." : string.Join(' ', names));
    }

    private async Task<(TwitchUser? User, IActionResult? Error)> ResolveUser(string? login, string parameterName)
    {
        login = TwitchName.Normalize(login);
        if (string.IsNullOrEmpty(login))
            return (null, BadRequest($"Please specify {parameterName}."));
        if (!TwitchName.IsValidLogin(login))
            return (null, BadRequest($"'{login}' is not a valid Twitch login."));
        var user = await twitchApi.GetUserByLogin(login);
        if (user?.Id is null)
            return (null, NotFound($"Twitch user '{login}' does not exist."));
        user.DisplayName ??= user.Login ?? login;
        user.Login ??= login.ToLowerInvariant();
        return (user, null);
    }

    private static string Humanize(TimeSpan span, int precision) =>
        span.Duration().Humanize(Math.Clamp(precision, 1, 7), CultureInfo.InvariantCulture,
            maxUnit: TimeUnit.Year, minUnit: TimeUnit.Second);
}
