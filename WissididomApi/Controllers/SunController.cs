using System.Globalization;
using Humanizer;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class SunController(SunService sun) : ControllerBase
{
    /// <summary>Today's sunrise, sunset and daylight duration for a place, in its local time.</summary>
    [HttpGet]
    public async Task<IActionResult> Today([FromQuery] string? location, [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(location))
            return BadRequest("Please specify a location.");
        if (location.Length > GeocodingService.MaxNameLength)
            return BadRequest($"The location must not be longer than {GeocodingService.MaxNameLength} characters.");
        format = string.IsNullOrWhiteSpace(format) ? "HH:mm" : format;

        var times = await sun.GetToday(location, cancellationToken);
        if (times is null)
            return NotFound($"Location '{location.Trim()}' not found.");
        var place = times.Location.DisplayName;
        if (times.Daylight == TimeSpan.Zero)
            return Ok($"{place}: polar night, the sun doesn't rise today.");
        if (times.Daylight >= TimeSpan.FromHours(24))
            return Ok($"{place}: midnight sun, the sun doesn't set today.");

        string Time(TimeOnly? time)
        {
            try
            {
                return time?.ToString(format, CultureInfo.InvariantCulture) ?? "unknown";
            }
            catch (FormatException)
            {
                throw new ArgumentException($"'{format}' is not a valid time format, e.g. HH:mm or h:mm tt.");
            }
        }

        try
        {
            var daylight = times.Daylight.Humanize(2, CultureInfo.InvariantCulture, minUnit: TimeUnit.Minute);
            return Ok($"{place}: sunrise {Time(times.Sunrise)}, sunset {Time(times.Sunset)} ({daylight} of daylight)");
        }
        catch (ArgumentException e)
        {
            return BadRequest(e.Message);
        }
    }
}
