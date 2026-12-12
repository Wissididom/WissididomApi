using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class LookupControllerTests : IClassFixture<ApiFactory>
{
    private const string Dictionary = "https://api.dictionaryapi.dev/api/v2/entries/en/";
    private const string ChannelId = "UCX6OQ3DkcsbYNE6H8uQQuVA";
    private const string Playlist = "PLFgquLnL59alCl_2TQvOiD5Vgm1hCaGSI";
    private const string EmptyPlaylist = "PLemptyemptyempty123";
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public LookupControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        var external = factory.External;

        external.Json($"{Dictionary}serendipity", new[]
        {
            new
            {
                word = "serendipity",
                phonetic = "/ˌsɛɹənˈdɪpɪti/",
                meanings = new[] { new { partOfSpeech = "noun", definitions = new[] { new { definition = "A combination\nof events that\thappen by chance." } } } },
            },
        });
        external.Json($"{Dictionary}long", new[]
        {
            new { word = "long", meanings = new[] { new { partOfSpeech = "adjective", definitions = new[] { new { definition = string.Join(' ', Enumerable.Repeat("very", 200)) } } } } },
        });

        external.Json("https://en.wikipedia.org/w/rest.php/v1/search/page?q=celeste%20game&limit=1", new { pages = new[] { new { key = "Celeste_(video_game)" } } });
        external.Json("https://en.wikipedia.org/api/rest_v1/page/summary/Celeste_%28video_game%29", new
        {
            type = "standard",
            title = "Celeste (video game)",
            extract = "Celeste is a 2018 platform game.",
            content_urls = new { desktop = new { page = "https://en.wikipedia.org/wiki/Celeste_(video_game)" } },
        });
        external.Json("https://de.wikipedia.org/w/rest.php/v1/search/page?q=AC%2FDC&limit=1", new { pages = new[] { new { key = "AC/DC" } } });
        external.Json("https://de.wikipedia.org/api/rest_v1/page/summary/AC%2FDC", new
        {
            type = "standard",
            title = "AC/DC",
            extract = string.Join(' ', Enumerable.Repeat("Rock.", 200)),
            content_urls = new { desktop = new { page = "https://de.wikipedia.org/wiki/AC/DC" } },
        });
        external.Json("https://en.wikipedia.org/w/rest.php/v1/search/page?q=mercury&limit=1", new { pages = new[] { new { key = "Mercury" } } });
        external.Json("https://en.wikipedia.org/api/rest_v1/page/summary/Mercury", new
        {
            type = "disambiguation",
            title = "Mercury",
            extract = "Mercury may refer to:",
            content_urls = new { desktop = new { page = "https://en.wikipedia.org/wiki/Mercury" } },
        });
        external.Json("https://en.wikipedia.org/w/rest.php/v1/search/page?q=qwxzz&limit=1", new { pages = Array.Empty<object>() });

        external.Text($"https://www.youtube.com/feeds/videos.xml?playlist_id=UULF{ChannelId[2..]}", Feed("Big Video", "https://www.youtube.com/watch?v=abc", ApiFactory.Now.AddDays(-3)));
        external.Text($"https://www.youtube.com/feeds/videos.xml?playlist_id=UUSH{ChannelId[2..]}", Feed("Tiny Short", "https://www.youtube.com/shorts/xyz", ApiFactory.Now.AddHours(-5)));
        // Playlist feeds are in playlist order, not by date
        external.Text($"https://www.youtube.com/feeds/videos.xml?playlist_id={Playlist}", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <feed xmlns:yt="http://www.youtube.com/xml/schemas/2015" xmlns="http://www.w3.org/2005/Atom">
              <title>Speedrun Highlights</title>
              <author><name>Some Channel</name></author>
              <entry><yt:videoId>first</yt:videoId><title>Playlist Opener</title><published>{ApiFactory.Now.AddDays(-400):yyyy-MM-ddTHH:mm:sszzz}</published></entry>
              <entry><yt:videoId>new</yt:videoId><title>Newest One</title><published>{ApiFactory.Now.AddDays(-2):yyyy-MM-ddTHH:mm:sszzz}</published></entry>
              <entry><yt:videoId>mid</yt:videoId><title>Middle</title><published>{ApiFactory.Now.AddDays(-30):yyyy-MM-ddTHH:mm:sszzz}</published></entry>
            </feed>
            """);
        external.Text($"https://www.youtube.com/feeds/videos.xml?channel_id={ChannelId}", Feed("Newest Upload", "https://www.youtube.com/shorts/new", ApiFactory.Now.AddSeconds(-10)));
    }

    private static string Feed(string title, string url, DateTimeOffset published) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <feed xmlns:yt="http://www.youtube.com/xml/schemas/2015" xmlns="http://www.w3.org/2005/Atom">
          <title>Videos</title>
          <author><name>Some Channel</name></author>
          <entry>
            <yt:videoId>abc</yt:videoId>
            <title>{title}</title>
            <link rel="alternate" href="{url}"/>
            <published>{published:yyyy-MM-ddTHH:mm:sszzz}</published>
          </entry>
          <entry>
            <title>Older</title>
            <link rel="alternate" href="https://www.youtube.com/watch?v=old"/>
          </entry>
        </feed>
        """;

    private async Task<(HttpStatusCode, string)> Get(string path, Dictionary<string, string?> query)
    {
        var response = await _client.GetAsync(QueryHelpers.AddQueryString(path, query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Define_ReturnsFirstDefinitionOnOneLine()
    {
        Assert.Equal((HttpStatusCode.OK, "serendipity /ˌsɛɹənˈdɪpɪti/ (noun): A combination of events that happen by chance."),
            await Get("/api/define", new() { ["word"] = "serendipity" }));
    }

    [Fact]
    public async Task Define_LongDefinitionFitsIntoAChatMessage()
    {
        var (status, body) = await Get("/api/define", new() { ["word"] = "long" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.Length <= 500, $"{body.Length} characters");
        Assert.EndsWith("…", body);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.BadRequest, "Please specify a word.")]
    [InlineData("qwxzz", HttpStatusCode.NotFound, "No definition found for 'qwxzz'.")]
    public async Task Define_Errors(string? word, HttpStatusCode status, string expected)
    {
        Assert.Equal((status, expected), await Get("/api/define", new() { ["word"] = word }));
    }

    [Fact]
    public async Task Wikipedia_ReturnsSummaryAndLink()
    {
        Assert.Equal((HttpStatusCode.OK, "Celeste is a 2018 platform game. https://en.wikipedia.org/wiki/Celeste_(video_game)"),
            await Get("/api/wikipedia", new() { ["query"] = "celeste game" }));
    }

    [Fact]
    public async Task Wikipedia_OtherLanguage_LongExtractIsShortenedButKeepsTheLink()
    {
        var (status, body) = await Get("/api/wikipedia", new() { ["query"] = "AC/DC", ["lang"] = "de" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.Length <= 500, $"{body.Length} characters");
        Assert.EndsWith("… https://de.wikipedia.org/wiki/AC/DC", body);
    }

    [Fact]
    public async Task Wikipedia_Disambiguation()
    {
        Assert.Equal((HttpStatusCode.OK, "Mercury may refer to several things: https://en.wikipedia.org/wiki/Mercury"),
            await Get("/api/wikipedia", new() { ["query"] = "mercury" }));
    }

    [Fact]
    public async Task Wikipedia_NotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "No Wikipedia article found for 'qwxzz'."),
            await Get("/api/wikipedia", new() { ["query"] = "qwxzz" }));
    }

    [Theory]
    [InlineData("evil.com/x?")]
    [InlineData("en.attacker.example")]
    [InlineData("e")]
    public async Task Wikipedia_LanguageCanNotPointToAnotherHost(string lang)
    {
        var before = _factory.External.Requests.Count;

        var (status, body) = await Get("/api/wikipedia", new() { ["query"] = "x", ["lang"] = lang });

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.EndsWith("is not a valid Wikipedia language code, e.g. en or de.", body);
        Assert.Equal(before, _factory.External.Requests.Count);
    }

    [Theory]
    [InlineData(null, "Latest from Some Channel: Big Video (3 days ago) https://www.youtube.com/watch?v=abc")]
    [InlineData("shorts", "Latest from Some Channel: Tiny Short (5 hours ago) https://www.youtube.com/shorts/xyz")]
    [InlineData("all", "Latest from Some Channel: Newest Upload (just now) https://www.youtube.com/shorts/new")]
    public async Task YouTube_ReturnsLatestUpload(string? type, string expected)
    {
        Assert.Equal((HttpStatusCode.OK, expected),
            await Get("/api/youtube/latest", new() { ["channelId"] = ChannelId, ["type"] = type }));
    }

    [Theory]
    [InlineData(null, null, null, null, "Please specify either channelId (starts with UC) or playlistId.")]
    [InlineData(ChannelId, Playlist, null, null, "Please specify either channelId (starts with UC) or playlistId.")]
    [InlineData("@MrBeast", null, null, null, "channelId must be the channel's id: UC followed by 22 characters.")]
    [InlineData(ChannelId, null, "live", null, "type must be 'videos', 'shorts' or 'all'.")]
    [InlineData(ChannelId, null, null, "first", "order only works with playlistId.")]
    [InlineData(null, Playlist, "shorts", null, "type only works with channelId. For playlists, use order=newest or order=first.")]
    [InlineData(null, Playlist, null, "random", "order must be 'newest' or 'first'.")]
    [InlineData(null, "PL&channel_id=x", null, null, "'PL&channel_id=x' is not a YouTube playlist id.")]
    [InlineData(null, "short", null, null, "'short' is not a YouTube playlist id.")]
    public async Task YouTube_InvalidInput(string? channelId, string? playlistId, string? type, string? order, string expected)
    {
        var before = _factory.External.Requests.Count;

        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get("/api/youtube/latest",
            new() { ["channelId"] = channelId, ["playlistId"] = playlistId, ["type"] = type, ["order"] = order }));
        Assert.Equal(before, _factory.External.Requests.Count);
    }

    [Theory]
    [InlineData(null, "Newest in Speedrun Highlights: Newest One (2 days ago) https://www.youtube.com/watch?v=new")]
    [InlineData("newest", "Newest in Speedrun Highlights: Newest One (2 days ago) https://www.youtube.com/watch?v=new")]
    [InlineData("FIRST", "First in Speedrun Highlights: Playlist Opener (1 year ago) https://www.youtube.com/watch?v=first")]
    public async Task YouTube_Playlist(string? order, string expected)
    {
        Assert.Equal((HttpStatusCode.OK, expected),
            await Get("/api/youtube/latest", new() { ["playlistId"] = Playlist, ["order"] = order }));
    }

    [Fact]
    public async Task YouTube_UploadsPlaylist_IsNamedAfterTheChannel()
    {
        Assert.Equal((HttpStatusCode.OK, "Newest in Some Channel: Big Video (3 days ago) https://www.youtube.com/watch?v=abc"),
            await Get("/api/youtube/latest", new() { ["playlistId"] = $"UULF{ChannelId[2..]}" }));
    }

    [Fact]
    public async Task YouTube_UnknownOrPrivatePlaylist_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Playlist not found, private, or empty."),
            await Get("/api/youtube/latest", new() { ["playlistId"] = "PLdoesnotexist1234" }));
    }

    [Fact]
    public async Task YouTube_EmptyPlaylist_ReturnsNotFound()
    {
        _factory.External.Text($"https://www.youtube.com/feeds/videos.xml?playlist_id={EmptyPlaylist}",
            """<feed xmlns="http://www.w3.org/2005/Atom"><title>Nothing here</title></feed>""");

        Assert.Equal((HttpStatusCode.NotFound, "Playlist not found, private, or empty."),
            await Get("/api/youtube/latest", new() { ["playlistId"] = EmptyPlaylist }));
    }

    [Fact]
    public async Task YouTube_NonFeedXml_ReturnsServiceUnavailable()
    {
        const string channel = "UCcccccccccccccccccccccc";
        _factory.External.Text($"https://www.youtube.com/feeds/videos.xml?playlist_id=UULF{channel[2..]}", "<html><body>Consent</body></html>");

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "YouTube is currently unavailable. Please try again later."),
            await Get("/api/youtube/latest", new() { ["channelId"] = channel }));
    }

    [Fact]
    public async Task YouTube_UnknownChannel_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Channel not found, or it has no uploads of that type."),
            await Get("/api/youtube/latest", new() { ["channelId"] = "UCaaaaaaaaaaaaaaaaaaaaaa" }));
    }

    [Fact]
    public async Task YouTube_FeedWithDtd_IsRejected()
    {
        // An XML external entity (XXE) attack must not read local files or expand entities
        const string channel = "UCbbbbbbbbbbbbbbbbbbbbbb";
        _factory.External.Text($"https://www.youtube.com/feeds/videos.xml?playlist_id=UULF{channel[2..]}", """
            <?xml version="1.0"?>
            <!DOCTYPE feed [<!ENTITY xxe SYSTEM "file:///etc/passwd">]>
            <feed xmlns="http://www.w3.org/2005/Atom"><entry><title>&xxe;</title></entry></feed>
            """);

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "YouTube is currently unavailable. Please try again later."),
            await Get("/api/youtube/latest", new() { ["channelId"] = channel }));
    }
}
