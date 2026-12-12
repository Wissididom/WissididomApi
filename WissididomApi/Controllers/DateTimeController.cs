using Microsoft.AspNetCore.Mvc;
using WissididomApi.JsonModels.Api;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class DateTimeController(TimeProvider timeProvider) : ControllerBase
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
        catch (Exception e)
        {
            return StatusCode(500, $"Unhandled Exception: {e.Message}");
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
        catch (Exception e)
        {
            return StatusCode(500, $"Unhandled Exception: {e.Message}");
        }
    }
}
