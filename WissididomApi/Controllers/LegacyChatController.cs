using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using WissididomApi.JsonModels.Api;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("legacy/chat")]
public class LegacyChatController(ILogger<LegacyChatController> logger) : ControllerBase
{
    [HttpGet("settings")]
    public IActionResult ChatSettings([FromQuery] LegacyChatSettingsRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);
        Telemetry.LegacyRequests.Add(1);
        // Logged so you can tell from the logs whether anyone still uses this endpoint before removing it.
        // Values are cleaned and shortened so a request can't forge or flood log lines.
        logger.LogInformation("Legacy endpoint used for channel {Channel} by {UserAgent}",
            Truncate(ChatText.Clean(request.ChannelName), 50), Truncate(ChatText.Clean(Request.Headers.UserAgent.ToString()), 200));
        var newDomain = Environment.GetEnvironmentVariable("NEW_DOMAIN");
        if (string.IsNullOrWhiteSpace(newDomain))
            return StatusCode(500, "NEW_DOMAIN is not configured.");

        var baseUrl = $"https://{newDomain}/api/chat/settings";
        var redirectUrl = QueryHelpers.AddQueryString(
            baseUrl,
            new Dictionary<string, StringValues>
            {
                ["BroadcasterLogin"] = request.ChannelName ?? string.Empty
            }
        );

        if (!Uri.TryCreate(redirectUrl, UriKind.Absolute, out var parsedRedirect))
        {
            return BadRequest("Invalid redirect target.");
        }

        return RedirectPermanent(parsedRedirect.ToString());
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
}
