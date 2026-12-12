using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class TwitchTopControllerTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public TwitchTopControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        var twitch = factory.Twitch;
        twitch.Respond("games", "Celeste", new[] { new { id = "491487", name = "Celeste" } });
        twitch.Respond("streams", "491487", new[]
        {
            new { user_name = "Alice", game_name = "Celeste", type = "live", viewer_count = 1234 },
            new { user_name = "Bob", game_name = "Celeste", type = "live", viewer_count = 1 },
        });
        // "minecraf" isn't an exact name, so the search finds the category
        twitch.Respond("games", "minecraf", Array.Empty<object>());
        twitch.Respond("search/categories", "minecraf", new[] { new { id = "27471", name = "Minecraft" } });
        twitch.Respond("streams", "27471", Array.Empty<object>());
        twitch.Respond("games", "nope", Array.Empty<object>());
        twitch.Respond("search/categories", "nope", Array.Empty<object>());
        twitch.Respond("streams", "", new[]
        {
            new { user_name = "KaiCenat", game_name = "Just Chatting", type = "live", viewer_count = 46664 },
            new { user_name = "xQc", game_name = "GTA V", type = "live", viewer_count = 30000 },
        });
    }

    private async Task<(HttpStatusCode, string)> Get(Dictionary<string, string?> query)
    {
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/twitch/top", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TopStreamsInCategory()
    {
        Assert.Equal((HttpStatusCode.OK, "Top Celeste streams: Alice (1,234 viewers), Bob (1 viewer)"),
            await Get(new() { ["game"] = "Celeste" }));
    }

    [Fact]
    public async Task TopStreamsOverall_NameTheirCategories()
    {
        Assert.Equal((HttpStatusCode.OK, "Top streams on Twitch: KaiCenat (46,664 viewers, Just Chatting), xQc (30,000 viewers, GTA V)"),
            await Get(new()));
    }

    [Fact]
    public async Task CategoryIsFoundBySearch_WhenNameIsNotExact()
    {
        Assert.Equal((HttpStatusCode.OK, "Nobody is streaming Minecraft right now."), await Get(new() { ["game"] = "minecraf" }));
    }

    [Fact]
    public async Task CountAndLanguage_AreSentToTwitch()
    {
        await Get(new() { ["game"] = "Celeste", ["count"] = "5", ["language"] = "DE" });

        Assert.Contains(_factory.Twitch.Requests, uri => uri.AbsolutePath == "/helix/streams" &&
            uri.Query.Contains("game_id=491487") && uri.Query.Contains("first=5") && uri.Query.Contains("language=de"));
    }

    [Fact]
    public async Task UnknownCategory_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Category 'nope' not found on Twitch."), await Get(new() { ["game"] = "nope" }));
    }

    [Theory]
    [InlineData("0", null, "count must be between 1 and 10.")]
    [InlineData("11", null, "count must be between 1 and 10.")]
    [InlineData("3", "german", "language must be a two-letter language code like en or de, or 'other'.")]
    [InlineData("3", "en&first=100", "language must be a two-letter language code like en or de, or 'other'.")]
    public async Task InvalidInput_ReturnsBadRequest(string count, string? language, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get(new() { ["count"] = count, ["language"] = language }));
    }
}
