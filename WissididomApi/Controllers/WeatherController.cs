using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class WeatherController(WeatherService weatherService) : ControllerBase
{
    private const int MaxLocationLength = 100;

    [HttpGet]
    public async Task<IActionResult> Current([FromQuery] string? location, [FromQuery] string? units,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(location))
            return BadRequest("Please specify a location.");
        if (location.Length > MaxLocationLength)
            return BadRequest($"The location must not be longer than {MaxLocationLength} characters.");
        var unitSystem = string.IsNullOrWhiteSpace(units) ? "metric" : units.Trim().ToLowerInvariant();
        if (unitSystem is not ("metric" or "imperial"))
            return BadRequest("units must be 'metric' or 'imperial'.");
        var imperial = unitSystem == "imperial";

        var report = await weatherService.GetCurrentWeather(location, imperial, cancellationToken);
        if (report is null)
            return NotFound($"Location '{location.Trim()}' not found.");

        var place = report.Location.Country is null ? report.Location.Name : $"{report.Location.Name}, {report.Location.Country}";
        var t = imperial ? "°F" : "°C";
        var wind = imperial ? "mph" : "km/h";
        return Ok(string.Create(CultureInfo.InvariantCulture,
            $"{place}: {report.Temperature:0.#} {t} (feels like {report.ApparentTemperature:0.#} {t}), " +
            $"{WeatherService.Describe(report.WeatherCode)}, humidity {report.Humidity}%, wind {report.WindSpeed:0.#} {wind}"));
    }
}
