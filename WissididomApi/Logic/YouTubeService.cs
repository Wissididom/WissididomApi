using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;

namespace WissididomApi.Logic;

/// <summary>
/// Latest uploads from YouTube's public RSS feeds, which need no API key. The feed of the uploads
/// playlist with the prefix UULF contains only regular videos, UUSH only Shorts.
/// </summary>
public partial class YouTubeService(IHttpClientFactory httpClientFactory, IMemoryCache cache)
{
    public const string Service = "YouTube";
    public const string FeedUrl = "https://www.youtube.com/feeds/videos.xml";

    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Yt = "http://www.youtube.com/xml/schemas/2015";

    public enum VideoType { Videos, Shorts, All }

    public record Video(string Channel, string Title, string Url, DateTimeOffset? Published);

    public static bool IsValidChannelId(string channelId) => ChannelIdRegex().IsMatch(channelId);

    /// <summary>Returns the latest upload, or null if the channel doesn't exist or has no uploads of that type.</summary>
    public async Task<Video?> GetLatest(string channelId, VideoType type, CancellationToken cancellationToken)
    {
        if (!IsValidChannelId(channelId))
            throw new ArgumentException($"'{channelId}' is not a YouTube channel id.");
        var key = $"youtube:{channelId}:{type}";
        if (cache.TryGetValue(key, out Video? cached))
            return cached;

        var query = type switch
        {
            VideoType.Videos => $"playlist_id=UULF{channelId[2..]}",
            VideoType.Shorts => $"playlist_id=UUSH{channelId[2..]}",
            _ => $"channel_id={channelId}",
        };
        var xml = await ExternalJson.GetString(httpClientFactory.CreateClient(ExternalJson.HttpClientName),
            $"{FeedUrl}?{query}", Service, cancellationToken, notFoundAsNull: true);
        var video = xml is null ? null : Parse(xml);
        cache.Set(key, video, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10), Size = 1 });
        return video;
    }

    private static Video? Parse(string xml)
    {
        XDocument document;
        try
        {
            // No DTDs and no external resources, so a malicious feed can't use XXE or entity expansion
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            });
            document = XDocument.Load(reader);
        }
        catch (XmlException e)
        {
            throw new UpstreamUnavailableException(Service, e);
        }

        var feed = document.Root;
        var entry = feed?.Elements(Atom + "entry").FirstOrDefault();
        if (feed is null || entry is null)
            return null;
        var videoId = entry.Element(Yt + "videoId")?.Value;
        var url = entry.Elements(Atom + "link").FirstOrDefault(l => (string?)l.Attribute("rel") == "alternate")?.Attribute("href")?.Value;
        if (url is null || !url.StartsWith("https://www.youtube.com/", StringComparison.Ordinal))
            url = videoId is null ? null : $"https://www.youtube.com/watch?v={videoId}";
        if (url is null)
            return null;
        var channel = feed.Element(Atom + "author")?.Element(Atom + "name")?.Value
                      ?? entry.Element(Atom + "author")?.Element(Atom + "name")?.Value ?? "This channel";
        DateTimeOffset? published = DateTimeOffset.TryParse(entry.Element(Atom + "published")?.Value,
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var p) ? p : null;
        return new Video(ChatText.Clean(channel), ChatText.Clean(entry.Element(Atom + "title")?.Value), url, published);
    }

    [GeneratedRegex("^UC[A-Za-z0-9_-]{22}$")]
    private static partial Regex ChannelIdRegex();
}
