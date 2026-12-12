using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.JsonModels.Twitch;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/twitch")]
public partial class TwitchTeamController(TwitchApi twitchApi) : ControllerBase
{
    /// <summary>Which members of a Twitch team are live right now.</summary>
    [HttpGet("team")]
    public async Task<IActionResult> Team([FromQuery] string? channel, [FromQuery] string? team)
    {
        team = string.IsNullOrWhiteSpace(team) ? null : team.Trim();
        if (team is not null && !TeamNameRegex().IsMatch(team))
            return BadRequest($"'{team}' is not a valid Twitch team name.");

        TwitchTeam? found;
        if (!string.IsNullOrWhiteSpace(channel))
        {
            var login = TwitchName.Normalize(channel);
            if (!TwitchName.IsValidLogin(login))
                return BadRequest($"'{login}' is not a valid Twitch login.");
            var user = await twitchApi.GetUserByLogin(login!);
            if (user?.Id is null)
                return NotFound($"Twitch user '{login}' does not exist.");
            var name = ChatText.Clean(user.DisplayName ?? user.Login ?? login);
            var teams = await twitchApi.GetChannelTeams(user.Id);
            if (teams.Length == 0)
                return NotFound($"{name} is not in a Twitch team.");
            var membership = team is null
                ? teams[0]
                : teams.FirstOrDefault(t => string.Equals(t.TeamName, team, StringComparison.OrdinalIgnoreCase));
            if (membership?.Id is null)
                return NotFound($"{name} is not in the team '{team}'. Teams: {string.Join(", ", teams.Select(t => t.TeamName))}");
            found = await twitchApi.GetTeam(id: membership.Id);
        }
        else if (team is not null)
        {
            found = await twitchApi.GetTeam(name: team);
        }
        else
        {
            return BadRequest("Please specify channel or team.");
        }

        if (found is null)
            return NotFound($"Twitch team '{team}' does not exist.");
        var teamName = ChatText.Clean(found.TeamDisplayName ?? found.TeamName ?? team);
        var memberIds = (found.Users ?? []).Select(u => u.UserId).OfType<string>().ToList();
        var live = await twitchApi.GetStreams(memberIds);
        if (live.Length == 0)
            return Ok($"Nobody from {teamName} is live right now.");

        var entries = live
            .OrderByDescending(s => s.ViewerCount)
            .Select(s =>
            {
                var name = ChatText.Clean(s.UserName ?? s.UserLogin);
                return string.IsNullOrWhiteSpace(s.GameName) ? name : $"{name} ({ChatText.Clean(s.GameName)})";
            });
        return Ok(ChatText.Truncate($"Live from {teamName}: {string.Join(", ", entries)}", ChatText.TwitchMessageLimit));
    }

    [GeneratedRegex("^[A-Za-z0-9_]{1,50}$")]
    private static partial Regex TeamNameRegex();
}
