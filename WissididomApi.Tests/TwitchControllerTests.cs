using System.Net;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class TwitchControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset Now = ApiFactory.Now;
    private readonly HttpClient _client = factory.CreateClient();
    private FakeTwitchHandler Twitch => factory.Twitch;

    private async Task<(HttpStatusCode Status, string Body)> Get(string url)
    {
        var response = await _client.GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Registers a user with a unique login and id and returns both.</summary>
    private (string Login, string Id) NewUser(string displayName = "Streamer", DateTime? createdAt = null)
    {
        var id = Random.Shared.NextInt64(1, long.MaxValue).ToString();
        var login = $"user_{id}";
        Twitch.Users[login] = new FakeTwitchHandler.User(id, displayName, createdAt);
        return (login, id);
    }

    [Theory]
    [InlineData("uptime")]
    [InlineData("game")]
    [InlineData("title")]
    [InlineData("shoutout")]
    [InlineData("schedule")]
    [InlineData("clip")]
    [InlineData("emotes")]
    public async Task MissingChannel_ReturnsBadRequest(string endpoint)
    {
        var (status, body) = await Get($"/api/twitch/{endpoint}");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Please specify channel.", body);
    }

    [Theory]
    [InlineData("a%26id%3D1")] // "a&id=1": must not be able to inject query parameters into the Twitch request
    [InlineData("bad%20name")]
    [InlineData("averyveryverylongloginname")]
    public async Task InvalidLogin_ReturnsBadRequestWithoutCallingTwitch(string login)
    {
        var before = Twitch.Requests.Count;

        var (status, body) = await Get($"/api/twitch/uptime?channel={login}");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.EndsWith("is not a valid Twitch login.", body);
        Assert.Equal(before, Twitch.Requests.Count);
    }

    [Fact]
    public async Task UnknownUser_ReturnsNotFound()
    {
        var (status, body) = await Get("/api/twitch/uptime?channel=nobody_here");

        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Equal("Twitch user 'nobody_here' does not exist.", body);
    }

    [Fact]
    public async Task Uptime_WhenLive_ReturnsDuration()
    {
        var (login, id) = NewUser();
        Twitch.Respond("streams", id, new[]
        {
            new { user_id = id, type = "live", started_at = Now - new TimeSpan(2, 13, 5) },
        });

        var (status, body) = await Get($"/api/twitch/uptime?channel=@{login}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Streamer has been live for 2 hours, 13 minutes, 5 seconds.", body);
    }

    [Fact]
    public async Task Uptime_HonorsPrecision()
    {
        var (login, id) = NewUser();
        Twitch.Respond("streams", id, new[] { new { user_id = id, type = "live", started_at = Now - new TimeSpan(2, 13, 5) } });

        var (_, body) = await Get($"/api/twitch/uptime?channel={login}&precision=1");

        Assert.Equal("Streamer has been live for 2 hours.", body);
    }

    [Fact]
    public async Task Uptime_WhenOffline_SaysSo()
    {
        var (login, _) = NewUser();

        var (status, body) = await Get($"/api/twitch/uptime?channel={login}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Streamer is offline.", body);
    }

    [Fact]
    public async Task Uptime_IsCached()
    {
        var (login, id) = NewUser();
        Twitch.Respond("streams", id, new[] { new { user_id = id, type = "live", started_at = Now.AddMinutes(-5) } });

        await Get($"/api/twitch/uptime?channel={login}");
        await Get($"/api/twitch/uptime?channel={login}");

        Assert.Single(Twitch.Requests, uri => uri.AbsolutePath == "/helix/streams" && uri.Query.Contains($"user_id={id}"));
        Assert.Single(Twitch.Requests, uri => uri.AbsolutePath == "/helix/users" && uri.Query.Contains($"login={login}"));
    }

    [Fact]
    public async Task AccountAge_ReturnsAgeAndCreationDate()
    {
        var (login, _) = NewUser("OldTimer", new DateTime(2022, 3, 1, 12, 0, 0, DateTimeKind.Utc));

        var (status, body) = await Get($"/api/twitch/accountage?user={login}&precision=1");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("OldTimer created their account 4 years ago (2022-03-01).", body);
    }

    [Fact]
    public async Task AccountAge_MissingUser_ReturnsBadRequest()
    {
        var (status, body) = await Get("/api/twitch/accountage");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Please specify user.", body);
    }

    [Fact]
    public async Task GameAndTitle_ComeFromChannelInformation()
    {
        var (login, id) = NewUser();
        Twitch.Respond("channels", id, new[] { new { broadcaster_id = id, game_name = "Celeste", title = "Any% attempts" } });

        Assert.Equal((HttpStatusCode.OK, "Celeste"), await Get($"/api/twitch/game?channel={login}"));
        Assert.Equal((HttpStatusCode.OK, "Any% attempts"), await Get($"/api/twitch/title?channel={login}"));
    }

    [Fact]
    public async Task GameAndTitle_WhenNotSet()
    {
        var (login, id) = NewUser();
        Twitch.Respond("channels", id, new[] { new { broadcaster_id = id, game_name = "", title = "" } });

        Assert.Equal((HttpStatusCode.OK, "No category set."), await Get($"/api/twitch/game?channel={login}"));
        Assert.Equal((HttpStatusCode.OK, "No title set."), await Get($"/api/twitch/title?channel={login}"));
    }

    [Fact]
    public async Task Shoutout_MentionsLastGame()
    {
        var (login, id) = NewUser("CoolStreamer");
        Twitch.Respond("channels", id, new[] { new { broadcaster_id = id, game_name = "Minecraft", title = "x" } });

        var (_, body) = await Get($"/api/twitch/shoutout?channel={login}");

        Assert.Equal($"Go check out CoolStreamer at https://twitch.tv/{login}! They were last seen playing Minecraft.", body);
    }

    [Fact]
    public async Task Shoutout_WithoutGame()
    {
        var (login, _) = NewUser("CoolStreamer");

        var (_, body) = await Get($"/api/twitch/shoutout?channel={login}");

        Assert.Equal($"Go check out CoolStreamer at https://twitch.tv/{login}!", body);
    }

    [Fact]
    public async Task Schedule_ReturnsNextNonCanceledSegment()
    {
        var (login, id) = NewUser();
        Twitch.Respond("schedule", id, new
        {
            segments = new object[]
            {
                new { start_time = Now.AddHours(-30), end_time = Now.AddHours(-28), title = "Past", category = (object?)null, canceled_until = (DateTimeOffset?)null },
                new { start_time = Now.AddHours(2), end_time = Now.AddHours(4), title = "Canceled", category = (object?)null, canceled_until = (DateTimeOffset?)Now.AddHours(4) },
                new { start_time = Now.AddHours(26), end_time = Now.AddHours(28), title = "Speedruns", category = (object?)new { name = "Celeste" }, canceled_until = (DateTimeOffset?)null },
            },
            vacation = (object?)null,
        });

        var (status, body) = await Get($"/api/twitch/schedule?channel={login}&timeZone=Europe/Berlin");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Streamer's next stream is on Monday, 14 December 2026 02:30 (Europe/Berlin), in 1 day, 2 hours: Speedruns - Celeste", body);
    }

    [Fact]
    public async Task Schedule_DuringVacation()
    {
        var (login, id) = NewUser();
        Twitch.Respond("schedule", id, new
        {
            segments = Array.Empty<object>(),
            vacation = new { start_time = Now.AddDays(-1), end_time = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero) },
        });

        var (_, body) = await Get($"/api/twitch/schedule?channel={login}&format=yyyy-MM-dd HH:mm");

        Assert.Equal("Streamer is on vacation until 2026-12-20 00:00 (UTC).", body);
    }

    [Fact]
    public async Task Schedule_WhenChannelHasNone()
    {
        var (login, _) = NewUser();

        var (status, body) = await Get($"/api/twitch/schedule?channel={login}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Streamer has no upcoming streams scheduled.", body);
    }

    [Fact]
    public async Task Schedule_WithUnknownTimeZone_ReturnsBadRequest()
    {
        var (login, _) = NewUser();

        var (status, body) = await Get($"/api/twitch/schedule?channel={login}&timeZone=Mars/Base");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Unknown time zone 'Mars/Base'.", body);
    }

    private (string Login, string Id) UserWithClips()
    {
        var user = NewUser();
        Twitch.Respond("clips", user.Id, new[]
        {
            new { url = "https://clips.twitch.tv/a", title = "Clip A", creator_name = "Alice", view_count = 10 },
            new { url = "https://clips.twitch.tv/b", title = "Clip B", creator_name = "Bob", view_count = 500 },
            new { url = "https://clips.twitch.tv/c", title = "Clip C", creator_name = "Carol", view_count = 42 },
        });
        return user;
    }

    [Fact]
    public async Task Clip_Top_ReturnsMostViewed()
    {
        var (login, _) = UserWithClips();

        var (_, body) = await Get($"/api/twitch/clip?channel={login}&mode=top");

        Assert.Equal("Clip B (clipped by Bob, 500 views): https://clips.twitch.tv/b", body);
    }

    [Fact]
    public async Task Clip_Random_ReturnsOneOfTheClips()
    {
        var (login, _) = UserWithClips();

        var (status, body) = await Get($"/api/twitch/clip?channel={login}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Matches(@"^Clip [ABC] \(clipped by \w+, \d+ views\): https://clips\.twitch\.tv/[abc]$", body);
    }

    [Fact]
    public async Task Clip_WithoutClipsOrWithInvalidMode()
    {
        var (login, _) = NewUser();

        Assert.Equal((HttpStatusCode.OK, "Streamer has no clips yet."), await Get($"/api/twitch/clip?channel={login}"));
        Assert.Equal((HttpStatusCode.BadRequest, "mode must be 'random' or 'top'."),
            await Get($"/api/twitch/clip?channel={login}&mode=worst"));
    }

    [Fact]
    public async Task Emotes_AreListed()
    {
        var (login, id) = NewUser();
        Twitch.Respond("chat/emotes", id, new[] { new { name = "streamerHi" }, new { name = "streamerGG" } });

        Assert.Equal((HttpStatusCode.OK, "streamerHi streamerGG"), await Get($"/api/twitch/emotes?channel={login}"));
    }

    [Fact]
    public async Task Emotes_WhenNone()
    {
        var (login, _) = NewUser();

        Assert.Equal((HttpStatusCode.OK, "Streamer has no channel emotes."), await Get($"/api/twitch/emotes?channel={login}"));
    }

    [Fact]
    public async Task TwitchClientError_IsPassedThrough()
    {
        var (login, id) = NewUser();
        Twitch.Responses[$"streams:{id}"] = () => FakeTwitchHandler.Error(HttpStatusCode.TooManyRequests, "Slow down");

        var (status, body) = await Get($"/api/twitch/uptime?channel={login}");

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        Assert.Equal("Twitch Error: Slow down", body);
    }

    [Fact]
    public async Task TwitchServerError_ReturnsServiceUnavailable()
    {
        var (login, id) = NewUser();
        Twitch.Responses[$"channels:{id}"] = () => new HttpResponseMessage(HttpStatusCode.BadGateway);

        var (status, body) = await Get($"/api/twitch/game?channel={login}");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Equal("Twitch is currently unavailable. Please try again later.", body);
    }

    [Fact]
    public async Task AppToken_IsSharedAcrossRequests()
    {
        var (login, _) = NewUser();
        for (var i = 0; i < 3; i++)
            await Get($"/api/twitch/uptime?channel={login}");
        await Get($"/api/twitch/game?channel={login}");

        Assert.Equal(1, Twitch.TokenRequests);
    }
}

/// <summary>Failure modes that need their own API instance, since they break Twitch for everyone.</summary>
public class TwitchFailureTests
{
    [Fact]
    public async Task TwitchUnreachable_ReturnsServiceUnavailable()
    {
        await using var factory = new ApiFactory();
        factory.Twitch.Down = true;

        var response = await factory.CreateClient().GetAsync("/api/twitch/uptime?channel=someone");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Twitch is currently unavailable. Please try again later.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task InvalidCredentials_ReturnGenericServerErrorWithoutDetails()
    {
        await using var factory = new ApiFactory();
        factory.Twitch.RejectCredentials = true;

        var response = await factory.CreateClient().GetAsync("/api/twitch/uptime?channel=someone");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("Internal server error.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RejectedTokens_AreRetriedOnlyOnce()
    {
        await using var factory = new ApiFactory();
        factory.Twitch.RejectTokens = true;

        var response = await factory.CreateClient().GetAsync("/api/twitch/uptime?channel=someone");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(2, factory.Twitch.TokenRequests);
        Assert.Equal(2, factory.Twitch.Requests.Count(uri => uri.AbsolutePath == "/helix/users"));
    }
}
