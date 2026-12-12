using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace WissididomApi.Tests.Infrastructure;

/// <summary>
/// Stands in for the Twitch API. Tests register users and responses keyed by unique logins/ids,
/// so tests sharing one factory don't interfere with each other.
/// </summary>
public class FakeTwitchHandler : HttpMessageHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public record User(string Id, string? DisplayName = null, DateTime? CreatedAt = null);

    /// <summary>login → user</summary>
    public ConcurrentDictionary<string, User> Users { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>broadcaster id → response returned by GET /helix/chat/settings</summary>
    public ConcurrentDictionary<string, Func<HttpResponseMessage>> ChatSettings { get; } = new();

    /// <summary>
    /// "{path}:{id}" → response for every other Helix endpoint. The id is the value of the first query parameter
    /// present out of user_id, broadcaster_id, game_id, name, query and id ("" if none).
    /// </summary>
    public ConcurrentDictionary<string, Func<HttpResponseMessage>> Responses { get; } = new();

    /// <summary>broadcaster ids whose next chat settings request is answered with 401 once</summary>
    public ConcurrentDictionary<string, bool> UnauthorizedOnce { get; } = new();

    public ConcurrentQueue<Uri> Requests { get; } = new();

    public int TokenRequests;

    /// <summary>The token endpoint rejects the client credentials.</summary>
    public volatile bool RejectCredentials;

    /// <summary>Helix answers every request with 401, even with a fresh token.</summary>
    public volatile bool RejectTokens;

    /// <summary>Twitch can't be reached at all.</summary>
    public volatile bool Down;

    public void Respond(string path, string id, object data) => Responses[$"{path}:{id}"] = () => Data(data);

    public static HttpResponseMessage Settings(object settings) => Data(new[] { settings });

    public static HttpResponseMessage Data(object data) => Json(HttpStatusCode.OK, new { data });

    public static HttpResponseMessage Error(HttpStatusCode status, string message) =>
        Json(status, new { error = status.ToString(), status = (int)status, message });

    public static HttpResponseMessage Json(HttpStatusCode status, object body) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json"),
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        Requests.Enqueue(uri);
        if (Down)
            throw new HttpRequestException("Connection refused");
        return Task.FromResult(Handle(uri, QueryHelpers.ParseQuery(uri.Query)));
    }

    private HttpResponseMessage Handle(Uri uri, Dictionary<string, Microsoft.Extensions.Primitives.StringValues> query)
    {
        if (uri.Host == "id.twitch.tv" && uri.AbsolutePath == "/oauth2/token")
        {
            Interlocked.Increment(ref TokenRequests);
            if (RejectCredentials)
                return Error(HttpStatusCode.BadRequest, "invalid client secret");
            return Json(HttpStatusCode.OK, new { access_token = $"token-{TokenRequests}", expires_in = 3600, token_type = "bearer" });
        }
        if (uri.Host != "api.twitch.tv" || !uri.AbsolutePath.StartsWith("/helix/"))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        if (RejectTokens)
            return Error(HttpStatusCode.Unauthorized, "Invalid OAuth token");
        var path = uri.AbsolutePath["/helix/".Length..];
        switch (path)
        {
            case "users":
                var users = query["login"]
                    .Where(login => login is not null && Users.ContainsKey(login))
                    .Select(login => Users[login!] is var u
                        ? new { id = u.Id, login = login!.ToLowerInvariant(), display_name = u.DisplayName ?? login, created_at = u.CreatedAt }
                        : null)
                    .ToArray();
                return Data(users);
            case "chat/settings":
                var broadcasterId = query["broadcaster_id"].ToString();
                if (UnauthorizedOnce.TryRemove(broadcasterId, out _))
                    return Error(HttpStatusCode.Unauthorized, "Invalid OAuth token");
                if (ChatSettings.TryGetValue(broadcasterId, out var response))
                    return response();
                return Error(HttpStatusCode.BadRequest, "Invalid broadcaster_id");
            default:
                // The first of these parameters that is present identifies the response; repeated values are joined with ','
                var id = new[] { "user_id", "broadcaster_id", "game_id", "name", "query", "id" }
                    .Select(key => query.TryGetValue(key, out var value) ? value.ToString() : null)
                    .FirstOrDefault(value => value is not null) ?? "";
                if (Responses.TryGetValue($"{path}:{id}", out var registered))
                    return registered();
                // Twitch answers 404 for channels without a schedule, and empty data for everything else
                return path == "schedule"
                    ? Error(HttpStatusCode.NotFound, "Not Found")
                    : Data(Array.Empty<object>());
        }
    }
}
