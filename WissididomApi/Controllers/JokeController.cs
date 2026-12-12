using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class JokeController(JokeService jokes) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? category, CancellationToken cancellationToken)
    {
        category = string.IsNullOrWhiteSpace(category) ? "any" : category.Trim().ToLowerInvariant();
        if (!JokeService.Categories.ContainsKey(category))
            return BadRequest($"Unknown category '{category}'. Categories: {string.Join(", ", JokeService.Categories.Keys)}.");
        return Ok(await jokes.GetJoke(category, cancellationToken));
    }
}
