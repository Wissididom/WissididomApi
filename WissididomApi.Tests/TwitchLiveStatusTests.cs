using System.Net;
using WissididomApi.Logic;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class TwitchLiveStatusTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset Now = ApiFactory.Now;
    private readonly HttpClient _client = factory.CreateClient();
    private FakeTwitchHandler Twitch => factory.Twitch;

    private async Task<(HttpStatusCode, string)> Get(string url)
    {
        var response = await _client.GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private (string Login, string Id) NewUser()
    {
        var id = Random.Shared.NextInt64(1, long.MaxValue).ToString();
        var login = $"user_{id}";
        Twitch.Users[login] = new FakeTwitchHandler.User(id, "Streamer");
        return (login, id);
    }

    private void Live((string Login, string Id) user, int viewers) =>
        Twitch.Respond("streams", user.Id, new[] { new { user_id = user.Id, type = "live", started_at = Now.AddHours(-1), viewer_count = viewers } });

    [Theory]
    [InlineData(12345, "Streamer is live with 12,345 viewers.")]
    [InlineData(1, "Streamer is live with 1 viewer.")]
    [InlineData(0, "Streamer is live with 0 viewers.")]
    public async Task Viewers_WhenLive(int viewers, string expected)
    {
        var user = NewUser();
        Live(user, viewers);

        Assert.Equal((HttpStatusCode.OK, expected), await Get($"/api/twitch/viewers?channel={user.Login}"));
    }

    [Fact]
    public async Task Viewers_WhenOffline()
    {
        var user = NewUser();

        Assert.Equal((HttpStatusCode.OK, "Streamer is offline."), await Get($"/api/twitch/viewers?channel={user.Login}"));
    }

    [Fact]
    public async Task LastSeen_WhenLive()
    {
        var user = NewUser();
        Live(user, 5);

        Assert.Equal((HttpStatusCode.OK, "Streamer is live right now!"), await Get($"/api/twitch/lastseen?channel={user.Login}"));
    }

    [Fact]
    public async Task LastSeen_UsesEndOfLatestBroadcast()
    {
        var user = NewUser();
        // Started 2 days and 5 hours ago and lasted 3 hours, so it ended 2 days and 2 hours ago
        Twitch.Respond("videos", user.Id, new[]
        {
            new { title = "Chill\nstream", created_at = Now - new TimeSpan(2, 5, 0, 0), duration = "3h0m0s", url = "https://www.twitch.tv/videos/1" },
        });

        Assert.Equal((HttpStatusCode.OK, "Streamer was last live 2 days, 2 hours ago: Chill stream"),
            await Get($"/api/twitch/lastseen?channel={user.Login}"));
        Assert.Contains(Twitch.Requests, uri => uri.AbsolutePath == "/helix/videos" && uri.Query.Contains("type=archive"));
    }

    [Fact]
    public async Task LastSeen_WithoutBroadcasts()
    {
        var user = NewUser();

        Assert.Equal((HttpStatusCode.OK, "Streamer has no recent past broadcasts."),
            await Get($"/api/twitch/lastseen?channel={user.Login}"));
    }

    [Theory]
    [InlineData("3h2m1s", 3, 2, 1)]
    [InlineData("45m", 0, 45, 0)]
    [InlineData("59s", 0, 0, 59)]
    [InlineData("10h5s", 10, 0, 5)]
    public void ParseDuration_ReadsTwitchFormat(string text, int hours, int minutes, int seconds)
    {
        Assert.Equal(new TimeSpan(hours, minutes, seconds), TwitchApi.ParseDuration(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("soon")]
    [InlineData("9999999h")]
    public void ParseDuration_RejectsGarbage(string? text)
    {
        Assert.Null(TwitchApi.ParseDuration(text));
    }
}
