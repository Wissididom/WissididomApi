using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class MathController : ControllerBase
{
    [HttpGet]
    public IActionResult Evaluate([FromQuery] string? expr, [FromQuery] int decimals = 6)
    {
        try
        {
            var result = MathEvaluator.Evaluate(expr ?? "");
            return Ok(NumberFormat.Format(result, Math.Clamp(decimals, 0, 15)));
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return BadRequest(e.Message);
        }
    }
}
