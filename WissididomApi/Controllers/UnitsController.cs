using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class UnitsController : ControllerBase
{
    [HttpGet("convert")]
    public IActionResult Convert([FromQuery] double? value, [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] int decimals = 2)
    {
        if (value is null || !double.IsFinite(value.Value))
            return BadRequest("Please specify a numeric value.");
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
            return BadRequest("Please specify from and to.");
        try
        {
            var (result, fromSymbol, toSymbol) = UnitConverter.Convert(value.Value, from, to);
            decimals = Math.Clamp(decimals, 0, 15);
            return Ok($"{NumberFormat.Format(value.Value, decimals)} {fromSymbol} = {NumberFormat.Format(result, decimals)} {toSymbol}");
        }
        catch (ArgumentException e)
        {
            return BadRequest(e.Message);
        }
    }
}
