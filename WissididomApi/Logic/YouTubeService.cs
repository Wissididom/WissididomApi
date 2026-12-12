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

    /// <summary>Which video of a playlist counts as its latest.</summary>
    public enum PlaylistOrder
    {
        /// <summary>The most recently published video among the feed's entries.</summary>
        Newest,

        /// <summary>The playlist's first video, for playlists that get new videos added at the top.</summary>
        First,
    }

    /// <param name="Source">The channel name, or for playlists the playlist's title.</param>
    /// <param name="Title">The video's title.</param>
    /// <param name="Url">Link to the video.</param>
    /// <param name="Published">When the video (not its playlist entry) was published.</param>
    public record Video(string Source, string Title, string Url, DateTimeOffset? Published);

    public static bool IsValidChannelId(string channelId) => ChannelIdRegex().IsMatch(channelId);

    /// <summary>
    /// Playlist ids are letters, digits, '-' and '_' (e.g. PL followed by 16 or 32 characters, or OLAK5uy_…
    /// for albums). The value is escaped in the request anyway; this only rejects obvious garbage early.
    /// </summary>
    public static bool IsValidPlaylistId(string playlistId) => PlaylistIdRegex().IsMatch(playlistId);

    /// <summary>Returns the latest upload, or null if the channel doesn't exist or has no uploads of that type.</summary>
    public async Task<Video?> GetLatest(string channelId, VideoType type, CancellationToken cancellationToken)
    {
        if (!IsValidChannelId(channelId))
            throw new ArgumentException($"'{channelId}' is not a YouTube channel id.");
        var query = type switch
        {
            VideoType.Videos => $"playlist_id=UULF{channelId[2..]}",
            VideoType.Shorts => $"playlist_id=UUSH{channelId[2..]}",
            _ => $"channel_id={channelId}",
        };
        // Channel and upload feeds are sorted newest first
        var feed = await GetFeed($"youtube:{channelId}:{type}", query, cancellationToken);
        var entry = feed?.Entries.FirstOrDefault();
        return feed is null || entry is null ? null : entry with { Source = feed.Author ?? "This channel" };
    }

    /// <summary>
    /// Returns the latest video of a playlist, or null if the playlist doesn't exist (or is private) or is empty.
    /// YouTube's playlist feeds list only the first 15 videos, in the playlist's order.
    /// </summary>
    public async Task<Video?> GetLatestInPlaylist(string playlistId, PlaylistOrder order, CancellationToken cancellationToken)
    {
        if (!IsValidPlaylistId(playlistId))
            throw new ArgumentException($"'{playlistId}' is not a YouTube playlist id.");
        var feed = await GetFeed($"youtube:playlist:{playlistId}", $"playlist_id={Uri.EscapeDataString(playlistId)}",
            cancellationToken);
        if (feed is null || feed.Entries.Count == 0)
            return null;
        var entry = order == PlaylistOrder.First
            ? feed.Entries[0]
            : feed.Entries.MaxBy(e => e.Published ?? DateTimeOffset.MinValue)!;
        // A channel's upload playlists (UU…) are titled just "Videos" or "Shorts", so name the channel instead
        var source = playlistId.StartsWith("UU", StringComparison.Ordinal) ? feed.Author ?? feed.Title : feed.Title ?? feed.Author;
        return entry with { Source = source ?? "This playlist" };
    }

    private sealed record Feed(string? Title, string? Author, List<Video> Entries);

    private async Task<Feed?> GetFeed(string cacheKey, string query, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(cacheKey, out Feed? cached))
            return cached;
        var xml = await ExternalJson.GetString(httpClientFactory.CreateClient(ExternalJson.HttpClientName),
            $"{FeedUrl}?{query}", Service, cancellationToken, notFoundAsNull: true);
        var feed = xml is null ? null : Parse(xml);
        cache.Set(cacheKey, feed, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10), Size = 1 });
        return feed;
    }

    private static Feed? Parse(string xml)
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

        var root = document.Root;
        if (root is null || root.Name != Atom + "feed")
            throw new UpstreamUnavailableException(Service);
        var entries = new List<Video>();
        foreach (var entry in root.Elements(Atom + "entry"))
        {
            var videoId = entry.Element(Yt + "videoId")?.Value;
            var url = entry.Elements(Atom + "link").FirstOrDefault(l => (string?)l.Attribute("rel") == "alternate")?.Attribute("href")?.Value;
            if (url is null || !url.StartsWith("https://www.youtube.com/", StringComparison.Ordinal))
                url = videoId is null ? null : $"https://www.youtube.com/watch?v={Uri.EscapeDataString(videoId)}";
            if (url is null)
                continue;
            DateTimeOffset? published = DateTimeOffset.TryParse(entry.Element(Atom + "published")?.Value,
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var p) ? p : null;
            entries.Add(new Video("", ChatText.Clean(entry.Element(Atom + "title")?.Value), url, published));
        }
        static string? Text(XElement? element) => element is null || string.IsNullOrWhiteSpace(element.Value) ? null : ChatText.Clean(element.Value);
        return new Feed(Text(root.Element(Atom + "title")), Text(root.Element(Atom + "author")?.Element(Atom + "name")), entries);
    }

    [GeneratedRegex("^UC[A-Za-z0-9_-]{22}$")]
    private static partial Regex ChannelIdRegex();

    [GeneratedRegex("^[A-Za-z0-9_-]{12,64}$")]
    private static partial Regex PlaylistIdRegex();
}
