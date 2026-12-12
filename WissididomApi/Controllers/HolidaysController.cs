using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public partial class HolidaysController(HolidayService holidays) : ControllerBase
{
    private const int MaxCount = 5;

    /// <summary>The next public holiday(s) in a country, optionally in one region.</summary>
    [HttpGet("next")]
    public async Task<IActionResult> Next([FromQuery] string? country, [FromQuery] string? region, [FromQuery] int count = 1,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(country) || country.Length > 60)
            return BadRequest("Please specify a country, e.g. country=DE or country=Germany.");
        if (count is < 1 or > MaxCount)
            return BadRequest($"count must be between 1 and {MaxCount}.");
        var found = await holidays.FindCountry(country, cancellationToken);
        if (found is null)
            return NotFound($"No holiday data for '{country.Trim()}'. Use a two-letter country code like DE or US.");
        region = string.IsNullOrWhiteSpace(region) ? null : region.Trim().ToUpperInvariant();
        if (region is not null && (!RegionRegex().IsMatch(region) || !region.StartsWith(found.Code + "-", StringComparison.Ordinal)))
            return BadRequest($"region must be a region code of {found.Name} like {found.Code}-XX.");

        var upcoming = (await holidays.GetUpcoming(found, region, cancellationToken)).Take(count).ToArray();
        var where = region is null ? found.Name : $"{found.Name} ({region})";
        if (upcoming.Length == 0)
            return Ok($"No upcoming public holidays known for {where}.");

        var today = holidays.Today();
        var entries = upcoming.Select(h => Describe(h, today, region is null)).ToArray();
        if (upcoming.Length == 1)
        {
            return Ok(upcoming[0].Date == today
                ? $"Today is a public holiday in {where}: {entries[0]}"
                : $"Next public holiday in {where}: {entries[0]}");
        }
        return Ok(ChatText.Truncate($"Next public holidays in {where}: {string.Join("; ", entries)}", ChatText.TwitchMessageLimit));
    }

    private static string Describe(HolidayService.Holiday holiday, DateOnly today, bool showRegions)
    {
        var name = string.Equals(holiday.Name, holiday.LocalName, StringComparison.OrdinalIgnoreCase)
            ? holiday.Name
            : $"{holiday.Name} ({holiday.LocalName})";
        var days = holiday.Date.DayNumber - today.DayNumber;
        var when = days switch
        {
            0 => "today",
            1 => "tomorrow",
            _ => $"in {days} days",
        };
        var date = holiday.Date.ToString("ddd, d MMM yyyy", CultureInfo.InvariantCulture);
        var regions = showRegions && holiday.Regions is { Length: > 0 } ? $", only in {string.Join(", ", holiday.Regions)}" : "";
        return $"{name} on {date} ({when}{regions})";
    }

    [GeneratedRegex("^[A-Z]{2}-[A-Z0-9]{1,3}$")]
    private static partial Regex RegionRegex();
}
