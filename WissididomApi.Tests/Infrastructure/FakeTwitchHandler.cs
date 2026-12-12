using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace WissididomApi.Tests.Infrastructure;

/// <summary>
/// Stands in for the Twitch API. Tests register users and chat settings keyed by
/// unique logins/ids, so tests sharing one factory don't interfere with each other.
/// </summary>
public class FakeTwitchHandler : HttpMessageHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>login → user id</summary>
    public ConcurrentDictionary<string, string> Users { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>broadcaster id → response returned by GET /helix/chat/settings</summary>
    public ConcurrentDictionary<string, Func<HttpResponseMessage>> ChatSettings { get; } = new();

    /// <summary>broadcaster ids whose next chat settings request is answered with 401 once</summary>
    public ConcurrentDictionary<string, bool> UnauthorizedOnce { get; } = new();

    public ConcurrentQueue<Uri> Requests { get; } = new();

    public static HttpResponseMessage Settings(object settings) => Json(HttpStatusCode.OK, new { data = new[] { settings } });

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
        var query = QueryHelpers.ParseQuery(uri.Query);

        if (uri.Host == "id.twitch.tv" && uri.AbsolutePath == "/oauth2/token")
            return Task.FromResult(Json(HttpStatusCode.OK, new { access_token = "test-token", expires_in = 3600, token_type = "bearer" }));

        if (uri.Host == "api.twitch.tv" && uri.AbsolutePath == "/helix/users")
        {
            var users = query["login"]
                .Where(login => login is not null && Users.ContainsKey(login))
                .Select(login => new { id = Users[login!], login })
                .ToArray();
            return Task.FromResult(Json(HttpStatusCode.OK, new { data = users }));
        }

        if (uri.Host == "api.twitch.tv" && uri.AbsolutePath == "/helix/chat/settings")
        {
            var broadcasterId = query["broadcaster_id"].ToString();
            if (UnauthorizedOnce.TryRemove(broadcasterId, out _))
                return Task.FromResult(Error(HttpStatusCode.Unauthorized, "Invalid OAuth token"));
            if (ChatSettings.TryGetValue(broadcasterId, out var response))
                return Task.FromResult(response());
            return Task.FromResult(Error(HttpStatusCode.BadRequest, "Invalid broadcaster_id"));
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
