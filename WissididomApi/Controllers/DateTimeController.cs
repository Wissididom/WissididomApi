using System.Globalization;
using Humanizer;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.JsonModels.Api;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class DateTimeController(TimeProvider timeProvider, GeocodingService geocoding) : ControllerBase
{
    [HttpGet("convert")]
    public IActionResult Convert([FromQuery] DateTimeConvertRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);
        try
        {
            var culture = DateTimeHelper.ResolveCulture(request.Culture);
            var fromZone = DateTimeHelper.ResolveTimeZone(request.FromTimeZone);
            var toZone = string.IsNullOrWhiteSpace(request.ToTimeZone)
                ? fromZone
                : DateTimeHelper.ResolveTimeZone(request.ToTimeZone);
            var parsed = DateTimeHelper.Parse(request.Value!, request.From, culture, fromZone);
            var converted = DateTimeHelper.ToZone(parsed, toZone);
            return Ok(DateTimeHelper.Format(converted, request.To, culture));
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            return BadRequest(e.Message);
        }
    }

    [HttpGet("weekday")]
    public IActionResult Weekday([FromQuery] WeekdayRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);
        try
        {
            var culture = DateTimeHelper.ResolveCulture(request.Culture);
            var zone = DateTimeHelper.ResolveTimeZone(request.TimeZone);
            var date = string.IsNullOrWhiteSpace(request.Date)
                ? DateTimeHelper.ToZone(timeProvider.GetUtcNow(), zone)
                : DateTimeHelper.Parse(request.Date, request.Format, culture, zone);
            return Ok(culture.DateTimeFormat.GetDayName(date.DayOfWeek));
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            return BadRequest(e.Message);
        }
    }

    /// <summary>The current date and time in a time zone, or in a place given by name (e.g. "Tokyo").</summary>
    [HttpGet("now")]
    public async Task<IActionResult> Now([FromQuery] string? timeZone, [FromQuery] string? location, [FromQuery] string? format,
        [FromQuery] string? culture, CancellationToken cancellationToken)
    {
        try
        {
            var cultureInfo = DateTimeHelper.ResolveCulture(culture);
            var prefix = "";
            TimeZoneInfo zone;
            if (!string.IsNullOrWhiteSpace(location))
            {
                if (!string.IsNullOrWhiteSpace(timeZone))
                    return BadRequest("Specify either timeZone or location, not both.");
                if (location.Length > GeocodingService.MaxNameLength)
                    return BadRequest($"The location must not be longer than {GeocodingService.MaxNameLength} characters.");
                var place = await geocoding.Find(location, "The location service", cancellationToken);
                if (place is null)
                    return NotFound($"Location '{location.Trim()}' not found.");
                if (place.TimeZone is null || !TimeZoneInfo.TryFindSystemTimeZoneById(place.TimeZone, out zone!))
                    return NotFound($"The time zone of {place.DisplayName} is unknown.");
                prefix = $"{place.DisplayName}: ";
            }
            else
            {
                zone = DateTimeHelper.ResolveTimeZone(timeZone);
            }
            var now = DateTimeHelper.ToZone(timeProvider.GetUtcNow(), zone);
            return Ok(prefix + DateTimeHelper.Format(now, string.IsNullOrWhiteSpace(format) ? "F" : format, cultureInfo));
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            return BadRequest(e.Message);
        }
    }

    /// <summary>Countdown to (or time since) a date, e.g. "12 days, 4 hours" or "3 days ago".</summary>
    [HttpGet("until")]
    public IActionResult Until([FromQuery] string? date, [FromQuery] string? format, [FromQuery] string? culture,
        [FromQuery] string? timeZone, [FromQuery] int precision = 3)
    {
        if (string.IsNullOrWhiteSpace(date))
            return BadRequest("Please specify date.");
        try
        {
            var cultureInfo = DateTimeHelper.ResolveCulture(culture);
            var zone = DateTimeHelper.ResolveTimeZone(timeZone);
            var target = DateTimeHelper.Parse(date, format, cultureInfo, zone);
            var remaining = target - timeProvider.GetUtcNow();
            if (remaining.Duration() < TimeSpan.FromSeconds(1))
                return Ok("now");
            var text = remaining.Duration().Humanize(Math.Clamp(precision, 1, 7), CultureInfo.InvariantCulture,
                maxUnit: TimeUnit.Year, minUnit: TimeUnit.Second);
            return Ok(remaining > TimeSpan.Zero ? text : $"{text} ago");
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            return BadRequest(e.Message);
        }
    }
}
