using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public partial class CurrencyController(CurrencyService currencyService) : ControllerBase
{
    private const decimal MaxAmount = 1_000_000_000_000m;

    [HttpGet("convert")]
    public async Task<IActionResult> Convert([FromQuery] decimal? amount, [FromQuery] string? from, [FromQuery] string? to,
        CancellationToken cancellationToken)
    {
        var value = amount ?? 1m;
        if (Math.Abs(value) > MaxAmount)
            return BadRequest($"The amount must be between -{MaxAmount:N0} and {MaxAmount:N0}.");
        if (!IsCurrencyCode(from) || !IsCurrencyCode(to))
            return BadRequest("Please specify from and to as three-letter currency codes, e.g. from=EUR&to=USD.");
        from = from!.ToUpperInvariant();
        to = to!.ToUpperInvariant();
        try
        {
            var result = await currencyService.Convert(value, from, to, cancellationToken);
            return Ok($"{NumberFormat.Format((double)value)} {from} = {NumberFormat.Format((double)result)} {to}");
        }
        catch (ArgumentException e)
        {
            return BadRequest(e.Message);
        }
    }

    private static bool IsCurrencyCode(string? code) => code is not null && CurrencyCodeRegex().IsMatch(code);

    [GeneratedRegex("^[A-Za-z]{3}$")]
    private static partial Regex CurrencyCodeRegex();
}
