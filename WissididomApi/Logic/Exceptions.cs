namespace WissididomApi.Logic;

/// <summary>An external service could not be reached or returned something unusable. Mapped to 503.</summary>
public class UpstreamUnavailableException(string service, Exception? innerException = null)
    : Exception($"{service} is currently unavailable.", innerException)
{
    public string Service { get; } = service;
}

/// <summary>Twitch rejected a request with a 4xx error. Mapped to Twitch's status code.</summary>
public class TwitchApiException(int statusCode, string? message) : Exception(message ?? "Unknown error")
{
    public int StatusCode { get; } = statusCode;
}
