using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Logic;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class SpeedrunControllerTests : IClassFixture<ApiFactory>
{
    private const string Api = "https://www.speedrun.com/api/v1/";
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public SpeedrunControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        var external = factory.External;

        // Celeste: found directly by its abbreviation
        external.Json($"{Api}games/celeste", new { data = new { id = "o1y9j9v6", names = new { international = "Celeste" } } });
        external.Json($"{Api}games/o1y9j9v6/categories", new
        {
            data = new object[]
            {
                new { id = "lvl", name = "Clear", type = "per-level" },
                new { id = "7kjpl1gk", name = "Any%", type = "per-game" },
                new { id = "xk9ry6xk", name = "100%", type = "per-game" },
                new { id = "zdn0m372", name = "True Ending", type = "per-game" },
                new { id = "empty", name = "Glitchless", type = "per-game" },
            },
        });
        external.Json($"{Api}leaderboards/o1y9j9v6/category/7kjpl1gk?top=1&embed=players", Board(1484.083, "2026-10-18",
            new object[] { new { names = new { international = "secureaccount" } } }));
        external.Json($"{Api}leaderboards/o1y9j9v6/category/xk9ry6xk?top=1&embed=players", Board(5025, "2025-01-02",
            new object[] { new { names = new { international = "Alice" } }, new { name = "GuestBob" } }));
        external.Json($"{Api}leaderboards/o1y9j9v6/category/zdn0m372?top=1&embed=players", Board(59.5, null, []));
        external.Json($"{Api}leaderboards/o1y9j9v6/category/empty?top=1&embed=players", new { data = new { runs = Array.Empty<object>() } });

        // Super Mario 64: not an abbreviation, so found by searching
        external.Json($"{Api}games?name=Super%20Mario%2064&max=1", new { data = new[] { new { id = "sm64id", names = new { international = "Super Mario 64" } } } });
        external.Json($"{Api}games/sm64id/categories", new { data = new[] { new { id = "120", name = "120 Star", type = "per-game" } } });
        external.Json($"{Api}leaderboards/sm64id/category/120?top=1&embed=players", Board(5822.5, "2024-05-05",
            new object[] { new { names = new { international = "Runner" } } }));

        external.Json($"{Api}games?name=nope&max=1", new { data = Array.Empty<object>() });
    }

    private static object Board(double seconds, string? date, object[] players) => new
    {
        data = new
        {
            runs = new[] { new { place = 1, run = new { weblink = "https://www.speedrun.com/run/1", date, times = new { primary_t = seconds } } } },
            players = new { data = players },
        },
    };

    private async Task<(HttpStatusCode, string)> Get(string? game, string? category = null)
    {
        var query = new Dictionary<string, string?>();
        if (game is not null) query["game"] = game;
        if (category is not null) query["category"] = category;
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/speedrun/wr", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null, "The Celeste - Any% WR is 24:44.083 by secureaccount (2026-10-18) https://www.speedrun.com/run/1")] // first per-game category
    [InlineData("any%", "The Celeste - Any% WR is 24:44.083 by secureaccount (2026-10-18) https://www.speedrun.com/run/1")]
    [InlineData("100", "The Celeste - 100% WR is 1:23:45 by Alice & GuestBob (2025-01-02) https://www.speedrun.com/run/1")]
    [InlineData("true", "The Celeste - True Ending WR is 0:59.500 https://www.speedrun.com/run/1")] // prefix match
    public async Task ReturnsWorldRecord(string? category, string expected)
    {
        Assert.Equal((HttpStatusCode.OK, expected), await Get("celeste", category));
    }

    [Fact]
    public async Task FindsGamesByName()
    {
        Assert.Equal((HttpStatusCode.OK, "The Super Mario 64 - 120 Star WR is 1:37:02.500 by Runner (2024-05-05) https://www.speedrun.com/run/1"),
            await Get("Super Mario 64"));
    }

    [Fact]
    public async Task CategoryWithoutRuns()
    {
        Assert.Equal((HttpStatusCode.OK, "Celeste - Glitchless has no runs yet."), await Get("celeste", "glitchless"));
    }

    [Fact]
    public async Task UnknownCategory_ListsTheCategories()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Category 'Clear' not found for Celeste. Categories: Any%, 100%, True Ending, Glitchless"),
            await Get("celeste", "Clear"));
    }

    [Fact]
    public async Task UnknownGame_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Game 'nope' not found on speedrun.com."), await Get("nope"));
    }

    [Theory]
    [InlineData(null, "Please specify a game, e.g. game=celeste or game=Super Mario 64.")]
    public async Task MissingGame_ReturnsBadRequest(string? game, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get(game));
    }

    [Fact]
    public async Task Lookups_AreCached()
    {
        await Get("celeste", "any%");
        await Get("celeste", "any%");

        Assert.Single(_factory.External.Requests, uri => uri.AbsoluteUri == $"{Api}games/celeste");
        Assert.Single(_factory.External.Requests, uri => uri.AbsoluteUri.StartsWith($"{Api}leaderboards/o1y9j9v6/category/7kjpl1gk"));
    }

    [Fact]
    public async Task Outage_ReturnsServiceUnavailable()
    {
        _factory.External.Down = FakeExternalHandler.Outage.ServerError;
        try
        {
            Assert.Equal((HttpStatusCode.ServiceUnavailable, "speedrun.com is currently unavailable. Please try again later."),
                await Get("some other game"));
        }
        finally
        {
            _factory.External.Down = FakeExternalHandler.Outage.None;
        }
    }

    [Theory]
    [InlineData(1484.083, "24:44.083")]
    [InlineData(5025, "1:23:45")]
    [InlineData(59.5, "0:59.500")]
    [InlineData(36000, "10:00:00")]
    public void FormatTime(double seconds, string expected)
    {
        Assert.Equal(expected, SpeedrunService.FormatTime(seconds));
    }
}
