using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using WissididomApi.JsonModels.Twitch;

namespace WissididomApi.Logic;

/// <summary>
/// Calls the Twitch Helix API with an app access token. Registered as a singleton so the token is
/// shared across requests. Read-only lookups are cached to protect the app's Twitch rate limit.
/// </summary>
public partial class TwitchApi
{
    private const string Service = "Twitch";
    private const string HelixBase = "https://api.twitch.tv/helix/";

    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly HttpClient _client;
    private readonly IMemoryCache _cache;
    private readonly SemaphoreSlim _authLock = new(1, 1);
    private AppAuthenticationResponse? _authData;

    public TwitchApi(string clientId, string clientSecret, string? userAgent = null, HttpMessageHandler? handler = null,
        IMemoryCache? cache = null)
    {
        _clientId = clientId;
        _clientSecret = clientSecret;
        _cache = cache ?? new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        _client = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _client.Timeout = TimeSpan.FromSeconds(10);
        _client.DefaultRequestHeaders.Add("Accept", "application/json");
        userAgent ??= $"WissididomApi/{Assembly.GetExecutingAssembly().GetName().Version}";
        _client.DefaultRequestHeaders.Add("User-Agent", userAgent);
    }

    public async Task<AppAuthenticationResponse?> Authenticate()
    {
        const string url = "https://id.twitch.tv/oauth2/token";
        var body = new Dictionary<string, string>
        {
            { "client_id", _clientId },
            { "client_secret", _clientSecret },
            { "grant_type", "client_credentials" },
        };
        using var response = await Send(() => _client.PostAsync(url, new FormUrlEncodedContent(body)));
        if (!response.IsSuccessStatusCode)
        {
            return new AppAuthenticationResponse { Error = await ReadError(response) };
        }
        _authData = await ReadJson<AppAuthenticationResponse>(response);
        return _authData;
    }

    public async Task<TwitchUser[]?> GetUsers(string[]? ids = null, string[]? logins = null)
    {
        var query = (ids ?? []).Select(id => Param("id", id))
            .Concat((logins ?? []).Select(login => Param("login", login)));
        using var response = await SendHelix("users", query);
        if (!response.IsSuccessStatusCode)
            return [new TwitchUser { Error = await ReadError(response) }];
        return (await ReadJson<HelixResponse<TwitchUser[]>>(response))?.Data ?? [];
    }

    public async Task<ChatSettings[]?> GetChatSettings(string broadcasterId, string? moderatorId = null)
    {
        var query = new List<KeyValuePair<string, string?>> { Param("broadcaster_id", broadcasterId) };
        if (moderatorId is not null)
            query.Add(Param("moderator_id", moderatorId));
        using var response = await SendHelix("chat/settings", query);
        if (!response.IsSuccessStatusCode)
            return [new ChatSettings { Error = await ReadError(response) }];
        return (await ReadJson<HelixResponse<ChatSettings[]>>(response))?.Data ?? [];
    }

    /// <summary>Looks up a user by login. Returns null if the user does not exist.</summary>
    public Task<TwitchUser?> GetUserByLogin(string login) =>
        Cached($"user:{login.ToLowerInvariant()}", TimeSpan.FromMinutes(10), async () =>
            (await GetHelix<TwitchUser[]>("users", Param("login", login)))?.FirstOrDefault());

    /// <summary>Returns the live stream of a user, or null if they are offline.</summary>
    public Task<TwitchStream?> GetStream(string userId) =>
        Cached($"stream:{userId}", TimeSpan.FromSeconds(30), async () =>
            (await GetHelix<TwitchStream[]>("streams", Param("user_id", userId)))?.FirstOrDefault(s => s.Type == "live"));

    public Task<TwitchChannel?> GetChannel(string broadcasterId) =>
        Cached($"channel:{broadcasterId}", TimeSpan.FromSeconds(60), async () =>
            (await GetHelix<TwitchChannel[]>("channels", Param("broadcaster_id", broadcasterId)))?.FirstOrDefault());

    /// <summary>Returns the upcoming schedule, or null if the broadcaster has none.</summary>
    public Task<TwitchSchedule?> GetSchedule(string broadcasterId) =>
        Cached($"schedule:{broadcasterId}", TimeSpan.FromMinutes(5), () =>
            GetHelix<TwitchSchedule>("schedule", Param("broadcaster_id", broadcasterId), Param("first", "10")));

    /// <summary>Returns up to 100 of the channel's clips, most viewed first.</summary>
    public async Task<TwitchClip[]> GetClips(string broadcasterId) =>
        await Cached($"clips:{broadcasterId}", TimeSpan.FromMinutes(5), () =>
            GetHelix<TwitchClip[]>("clips", Param("broadcaster_id", broadcasterId), Param("first", "100"))) ?? [];

    public async Task<TwitchEmote[]> GetChannelEmotes(string broadcasterId) =>
        await Cached($"emotes:{broadcasterId}", TimeSpan.FromMinutes(10), () =>
            GetHelix<TwitchEmote[]>("chat/emotes", Param("broadcaster_id", broadcasterId))) ?? [];

    /// <summary>Returns the most recent past broadcast (VOD), or null if there is none.</summary>
    public Task<TwitchVideo?> GetLatestBroadcast(string userId) =>
        Cached($"broadcast:{userId}", TimeSpan.FromMinutes(5), async () =>
            (await GetHelix<TwitchVideo[]>("videos", Param("user_id", userId), Param("type", "archive"), Param("first", "1")))?.FirstOrDefault());

    /// <summary>Parses Twitch's video duration format, e.g. "3h2m1s".</summary>
    public static TimeSpan? ParseDuration(string? duration)
    {
        if (string.IsNullOrEmpty(duration))
            return null;
        var match = System.Text.RegularExpressions.Regex.Match(duration, @"^(?:(\d{1,6})h)?(?:(\d{1,6})m)?(?:(\d{1,6})s)?$");
        if (!match.Success)
            return null;
        int Part(int group) => match.Groups[group].Success ? int.Parse(match.Groups[group].Value) : 0;
        return new TimeSpan(Part(1), Part(2), Part(3));
    }

    private async Task<T?> Cached<T>(string key, TimeSpan ttl, Func<Task<T?>> factory)
    {
        key = $"twitch:{key}";
        if (_cache.TryGetValue(key, out T? cached))
            return cached;
        var value = await factory();
        _cache.Set(key, value, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl, Size = 1 });
        return value;
    }

    /// <summary>GETs a Helix endpoint and returns its "data". Returns default for 404.</summary>
    private async Task<T?> GetHelix<T>(string path, params KeyValuePair<string, string?>[] query)
    {
        using var response = await SendHelix(path, query);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return default;
        if (!response.IsSuccessStatusCode)
            throw new TwitchApiException((int)response.StatusCode, (await ReadError(response))?.Message);
        return (await ReadJson<HelixResponse<T>>(response)) is { } body ? body.Data : default;
    }

    private async Task<HttpResponseMessage> SendHelix(string path, IEnumerable<KeyValuePair<string, string?>> query)
    {
        // QueryHelpers escapes every value, so user input can't add or change query parameters
        var url = QueryHelpers.AddQueryString(HelixBase + path, query);
        var token = await GetAccessToken();
        var response = await Send(() => _client.SendAsync(HelixRequest(url, token)));
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return CheckServerError(response);

        // The token expired or was revoked: get a new one and retry exactly once
        response.Dispose();
        token = await GetAccessToken(rejectedToken: token);
        response = await Send(() => _client.SendAsync(HelixRequest(url, token)));
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new InvalidOperationException("Twitch rejected a freshly issued app access token.");
        }
        return CheckServerError(response);
    }

    private HttpRequestMessage HelixRequest(string url, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Client-ID", _clientId);
        return request;
    }

    private async Task<string> GetAccessToken(string? rejectedToken = null)
    {
        if (IsUsable(_authData, rejectedToken))
            return _authData!.AccessToken!;
        await _authLock.WaitAsync();
        try
        {
            // Another request may have refreshed the token while we waited
            if (IsUsable(_authData, rejectedToken))
                return _authData!.AccessToken!;
            var auth = await Authenticate();
            if (auth?.AccessToken is null)
                throw new InvalidOperationException(
                    $"Failed to authenticate with the Twitch API ({auth?.Error?.Message}). Check TWITCH_CLIENT_ID and TWITCH_CLIENT_SECRET.");
            return auth.AccessToken;
        }
        finally
        {
            _authLock.Release();
        }
    }

    private static bool IsUsable(AppAuthenticationResponse? auth, string? rejectedToken) =>
        auth?.AccessToken is not null &&
        auth.AccessToken != rejectedToken &&
        (auth.ExpiresAt is null || auth.ExpiresAt > DateTime.UtcNow.AddMinutes(1));

    private static async Task<HttpResponseMessage> Send(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            return await send();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new UpstreamUnavailableException(Service, e);
        }
    }

    private static HttpResponseMessage CheckServerError(HttpResponseMessage response)
    {
        if ((int)response.StatusCode < 500)
            return response;
        response.Dispose();
        throw new UpstreamUnavailableException(Service);
    }

    private static async Task<T?> ReadJson<T>(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>();
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or HttpRequestException or TaskCanceledException)
        {
            throw new UpstreamUnavailableException(Service, e);
        }
    }

    private static async Task<TwitchError?> ReadError(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<TwitchError>();
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return new TwitchError { Status = (int)response.StatusCode, Message = response.ReasonPhrase };
        }
    }

    private static KeyValuePair<string, string?> Param(string key, string value) => new(key, value);
}
