using System.Net;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class ChatControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private FakeTwitchHandler Twitch => factory.Twitch;

    private static string NewId() => Random.Shared.NextInt64(1, long.MaxValue).ToString();

    private async Task<(HttpStatusCode Status, string Body)> Get(string query)
    {
        var response = await _client.GetAsync($"/api/chat/settings{query}");
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?broadcasterId=1&broadcasterLogin=someone")]
    [InlineData("?broadcasterId=1&moderatorId=2&moderatorLogin=mod")]
    [InlineData("?broadcasterId=abc")]
    [InlineData("?broadcasterId=1&moderatorId=abc")]
    [InlineData("?broadcasterLogin=a%26id%3D1")] // "a&id=1": must not be able to inject Twitch query parameters
    [InlineData("?broadcasterLogin=someone&moderatorLogin=bad%20name")]
    public async Task InvalidParameterCombinations_ReturnBadRequest(string query)
    {
        var (status, _) = await Get(query);

        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task UnknownBroadcasterLogin_ReturnsBadRequest()
    {
        var (status, body) = await Get($"?broadcasterLogin=u{NewId()}");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Failed to resolve broadcaster id. Did you make a typo?", body);
    }

    [Fact]
    public async Task NoRestrictions_ReturnsAllGood()
    {
        var id = NewId();
        Twitch.ChatSettings[id] = () => FakeTwitchHandler.Settings(new { broadcaster_id = id });

        var (status, body) = await Get($"?broadcasterId={id}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("All good, no restrictions detected!", body);
    }

    [Fact]
    public async Task AllRestrictions_AreListed()
    {
        var id = NewId();
        Twitch.ChatSettings[id] = () => FakeTwitchHandler.Settings(new
        {
            broadcaster_id = id,
            emote_mode = true,
            follower_mode = true,
            follower_mode_duration = 60 * 24 + 30, // minutes
            slow_mode = true,
            slow_mode_wait_time = 30, // seconds
            subscriber_mode = true,
            unique_chat_mode = true,
        });

        var (status, body) = await Get($"?broadcasterId={id}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(
            "emote-only mode enabled | 1 day, 30 minutes follower-only mode enabled | 30 seconds slow-mode enabled | subscriber-only mode enabled | unique-chat-mode enabled",
            body);
    }

    [Fact]
    public async Task BroadcasterAndModeratorLogins_AreResolvedToIds()
    {
        var login = $"s{NewId()}";
        var modLogin = $"m{NewId()}";
        var id = NewId();
        var modId = NewId();
        Twitch.Users[login] = new(id);
        Twitch.Users[modLogin] = new(modId);
        Twitch.ChatSettings[id] = () => FakeTwitchHandler.Settings(new { broadcaster_id = id, emote_mode = true });

        var (status, body) = await Get($"?broadcasterLogin=@{login}&moderatorLogin={modLogin}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("emote-only mode enabled", body);
        Assert.Contains(Twitch.Requests, uri =>
            uri.AbsolutePath == "/helix/chat/settings" &&
            uri.Query.Contains($"broadcaster_id={id}") &&
            uri.Query.Contains($"moderator_id={modId}"));
    }

    [Fact]
    public async Task TwitchError_IsPassedThroughWithItsStatusCode()
    {
        var id = NewId();
        Twitch.ChatSettings[id] = () => FakeTwitchHandler.Error(HttpStatusCode.TooManyRequests, "Slow down");

        var (status, body) = await Get($"?broadcasterId={id}");

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        Assert.Equal("Twitch Error: Slow down", body);
    }

    [Fact]
    public async Task EmptyTwitchResponse_ReturnsServerError()
    {
        var id = NewId();
        Twitch.ChatSettings[id] = () => FakeTwitchHandler.Json(HttpStatusCode.OK, new { data = Array.Empty<object>() });

        var (status, body) = await Get($"?broadcasterId={id}");

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Equal("Somehow the chat settings response from Twitch was empty...", body);
    }

    [Fact]
    public async Task ExpiredToken_IsRefreshedAndRequestRetried()
    {
        var id = NewId();
        Twitch.UnauthorizedOnce[id] = true;
        Twitch.ChatSettings[id] = () => FakeTwitchHandler.Settings(new { broadcaster_id = id, subscriber_mode = true });

        var (status, body) = await Get($"?broadcasterId={id}");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("subscriber-only mode enabled", body);
    }
}
