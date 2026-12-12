using Microsoft.AspNetCore.Mvc;
using WissididomApi.Logic;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public class SpeedrunController(SpeedrunService speedrun) : ControllerBase
{
    private const int MaxLength = 100;

    /// <summary>The world record of a game's category on speedrun.com.</summary>
    [HttpGet("wr")]
    public async Task<IActionResult> WorldRecord([FromQuery] string? game, [FromQuery] string? category,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(game))
            return BadRequest("Please specify a game, e.g. game=celeste or game=Super Mario 64.");
        if (game.Length > MaxLength || category?.Length > MaxLength)
            return BadRequest($"game and category must not be longer than {MaxLength} characters.");

        var found = await speedrun.FindGame(game, cancellationToken);
        if (found is null)
            return NotFound($"Game '{game.Trim()}' not found on speedrun.com.");
        var foundCategory = SpeedrunService.FindCategory(found, category);
        if (foundCategory is null)
        {
            var categories = ChatText.Truncate(string.Join(", ", found.Categories.Select(c => c.Name)), 300);
            return found.Categories.Length == 0
                ? NotFound($"{found.Name} has no full-game categories.")
                : NotFound($"Category '{category?.Trim()}' not found for {found.Name}. Categories: {categories}");
        }

        var record = await speedrun.GetWorldRecord(found, foundCategory, cancellationToken);
        if (record is null)
            return Ok($"{found.Name} - {foundCategory.Name} has no runs yet.");
        var players = record.Players.Length == 0 ? "" : $" by {string.Join(" & ", record.Players)}";
        var date = record.Date is null ? "" : $" ({record.Date})";
        var url = record.Url is null ? "" : $" {record.Url}";
        return Ok($"The {record.Game} - {record.Category} WR is {SpeedrunService.FormatTime(record.Seconds)}{players}{date}{url}");
    }
}
