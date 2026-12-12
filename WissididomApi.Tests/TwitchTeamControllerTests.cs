using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class TwitchTeamControllerTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public TwitchTeamControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        var twitch = factory.Twitch;
        twitch.Users["member1"] = new("101", "Member1");
        twitch.Users["loner"] = new("999", "Loner");
        twitch.Users["multi"] = new("555", "Multi");

        twitch.Respond("teams/channel", "101", new[] { new { id = "t1", team_name = "speedgang", team_display_name = "Speed Gang" } });
        twitch.Respond("teams/channel", "555", new[]
        {
            new { id = "t1", team_name = "speedgang", team_display_name = "Speed Gang" },
            new { id = "t2", team_name = "quiet", team_display_name = "Quiet Team" },
        });
        twitch.Respond("teams", "t1", new[]
        {
            new
            {
                id = "t1", team_name = "speedgang", team_display_name = "Speed Gang",
                users = new[] { Member("101", "Member1"), Member("102", "Member2"), Member("103", "Member3") },
            },
        });
        twitch.Respond("teams", "speedgang", new[]
        {
            new { id = "t1", team_name = "speedgang", team_display_name = "Speed Gang", users = new[] { Member("101", "Member1"), Member("102", "Member2"), Member("103", "Member3") } },
        });
        twitch.Respond("teams", "t2", new[] { new { id = "t2", team_name = "quiet", team_display_name = "Quiet Team", users = new[] { Member("201", "Sleepy") } } });
        twitch.Respond("streams", "101,102,103", new[]
        {
            new { user_name = "Member1", game_name = "Celeste", type = "live", viewer_count = 10 },
            new { user_name = "Member3", game_name = "", type = "live", viewer_count = 500 },
        });
        twitch.Respond("streams", "201", Array.Empty<object>());
    }

    private static object Member(string id, string name) => new { user_id = id, user_login = name.ToLowerInvariant(), user_name = name };

    private async Task<(HttpStatusCode, string)> Get(Dictionary<string, string?> query)
    {
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/twitch/team", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ByChannel_ListsLiveMembersByViewers()
    {
        Assert.Equal((HttpStatusCode.OK, "Live from Speed Gang: Member3, Member1 (Celeste)"), await Get(new() { ["channel"] = "@member1" }));
    }

    [Fact]
    public async Task ByTeamName()
    {
        Assert.Equal((HttpStatusCode.OK, "Live from Speed Gang: Member3, Member1 (Celeste)"), await Get(new() { ["team"] = "speedgang" }));
    }

    [Fact]
    public async Task ChannelInSeveralTeams_TeamCanBeChosen()
    {
        Assert.Equal((HttpStatusCode.OK, "Live from Speed Gang: Member3, Member1 (Celeste)"), await Get(new() { ["channel"] = "multi" }));
        Assert.Equal((HttpStatusCode.OK, "Nobody from Quiet Team is live right now."), await Get(new() { ["channel"] = "multi", ["team"] = "QUIET" }));
        Assert.Equal((HttpStatusCode.NotFound, "Multi is not in the team 'other'. Teams: speedgang, quiet"),
            await Get(new() { ["channel"] = "multi", ["team"] = "other" }));
    }

    [Fact]
    public async Task ChannelWithoutTeam_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Loner is not in a Twitch team."), await Get(new() { ["channel"] = "loner" }));
    }

    [Fact]
    public async Task UnknownTeam_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Twitch team 'ghosts' does not exist."), await Get(new() { ["team"] = "ghosts" }));
    }

    [Theory]
    [InlineData(null, null, "Please specify channel or team.")]
    [InlineData(null, "bad team", "'bad team' is not a valid Twitch team name.")]
    [InlineData("a&id=1", null, "'a&id=1' is not a valid Twitch login.")]
    public async Task InvalidInput_ReturnsBadRequest(string? channel, string? team, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get(new() { ["channel"] = channel, ["team"] = team }));
    }

    [Fact]
    public async Task LargeTeams_AreQueriedInBatchesOf100()
    {
        var members = Enumerable.Range(1000, 150).Select(i => Member(i.ToString(), $"m{i}")).ToArray();
        _factory.Twitch.Respond("teams", "bigteam", new[] { new { id = "big", team_name = "bigteam", team_display_name = "Big Team", users = members } });

        Assert.Equal((HttpStatusCode.OK, "Nobody from Big Team is live right now."), await Get(new() { ["team"] = "bigteam" }));
        var batches = _factory.Twitch.Requests.Where(uri => uri.AbsolutePath == "/helix/streams" && uri.Query.Contains("user_id=1000")
            || uri.AbsolutePath == "/helix/streams" && uri.Query.Contains("user_id=1100")).ToList();
        Assert.Equal(2, batches.Count);
        Assert.All(batches, uri => Assert.True(uri.Query.Split('&').Count(p => p.StartsWith("user_id=")) <= 100));
    }
}
