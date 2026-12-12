using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;

namespace WissididomApi.Controllers;

[Route("api/[controller]")]
public partial class RandomController : ControllerBase
{
    private const int MaxDice = 100;
    private const int MaxSides = 1_000_000;
    private const int MaxOptions = 100;
    private const int MaxNameLength = 50;

    private static readonly string[] EightBallAnswers =
    [
        // positive
        "Absolutely.", "Without a doubt.", "Yes, definitely.", "All signs point to yes.", "Most likely.",
        "Looks good to me.", "Chat says yes.",
        // neutral
        "Ask again later.", "Hard to say right now.", "The future is hazy.", "Try asking again after the next ad break.",
        // negative
        "Don't count on it.", "Very doubtful.", "No.", "Chat says no.", "Not a chance.",
    ];

    /// <summary>Rolls dice in standard notation, e.g. "d20", "2d6" or "3d8+2".</summary>
    [HttpGet("dice")]
    public IActionResult Dice([FromQuery] string? roll)
    {
        var notation = string.IsNullOrWhiteSpace(roll) ? "1d6" : roll.Replace(" ", "");
        var match = DiceRegex().Match(notation);
        if (!match.Success)
            return BadRequest("Use dice notation like d20, 2d6 or 3d8+2.");
        var count = match.Groups["count"].Success ? int.Parse(match.Groups["count"].Value) : 1;
        var sides = int.Parse(match.Groups["sides"].Value);
        var modifier = match.Groups["modifier"].Success ? int.Parse(match.Groups["modifier"].Value) : 0;
        if (count is < 1 or > MaxDice)
            return BadRequest($"You can roll between 1 and {MaxDice} dice.");
        if (sides is < 2 or > MaxSides)
            return BadRequest($"Dice need between 2 and {MaxSides} sides.");

        var rolls = Enumerable.Range(0, count).Select(_ => Random.Shared.Next(1, sides + 1)).ToArray();
        var total = rolls.Sum(r => (long)r) + modifier;
        var label = $"{count}d{sides}{(modifier == 0 ? "" : modifier.ToString("+0;-0"))}";
        if (count == 1 && modifier == 0)
            return Ok($"🎲 {label}: {total}");
        var modifierText = modifier == 0 ? "" : $" {(modifier > 0 ? "+" : "-")} {Math.Abs(modifier)}";
        return Ok($"🎲 {label}: [{string.Join(", ", rolls)}]{modifierText} = {total}");
    }

    [HttpGet("coin")]
    public IActionResult Coin() => Ok(Random.Shared.Next(2) == 0 ? "Heads" : "Tails");

    [HttpGet("8ball")]
    public IActionResult EightBall() => Ok(EightBallAnswers[Random.Shared.Next(EightBallAnswers.Length)]);

    /// <summary>Picks one of several options, e.g. options=pizza,sushi,tacos.</summary>
    [HttpGet("pick")]
    public IActionResult Pick([FromQuery] string? options, [FromQuery] string? separator)
    {
        if (string.IsNullOrWhiteSpace(options))
            return BadRequest("Please specify options, e.g. options=pizza,sushi,tacos.");
        var sep = string.IsNullOrEmpty(separator) ? "," : separator;
        var items = options.Split(sep, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (items.Length == 0)
            return BadRequest("Please specify at least one option.");
        if (items.Length > MaxOptions)
            return BadRequest($"Please specify at most {MaxOptions} options.");
        return Ok(items[Random.Shared.Next(items.Length)]);
    }

    /// <summary>A random whole number between min and max (both inclusive).</summary>
    [HttpGet("number")]
    public IActionResult Number([FromQuery] long min = 1, [FromQuery] long max = 100)
    {
        if (min > max)
            return BadRequest("min must not be greater than max.");
        if (max == long.MaxValue)
            return BadRequest($"max must be less than {long.MaxValue}.");
        return Ok(Random.Shared.NextInt64(min, max + 1).ToString());
    }

    /// <summary>
    /// A "compatibility" percentage for two names. It is derived from the names, so the same pair
    /// (in either order, ignoring case and a leading '@') always gets the same result.
    /// </summary>
    [HttpGet("love")]
    public IActionResult Love([FromQuery] string? a, [FromQuery] string? b)
    {
        static string Name(string? s) => (s?.Trim().TrimStart('@') ?? "").Trim();
        var first = Name(a);
        var second = Name(b);
        if (first.Length == 0 || second.Length == 0)
            return BadRequest("Please specify two names as a and b.");
        if (first.Length > MaxNameLength || second.Length > MaxNameLength)
            return BadRequest($"Names must not be longer than {MaxNameLength} characters.");
        first = WissididomApi.Logic.ChatText.Clean(first);
        second = WissididomApi.Logic.ChatText.Clean(second);
        if (string.Equals(first, second, StringComparison.OrdinalIgnoreCase))
            return Ok($"💘 {first} loves themselves 100%. Self-love is important!");

        var pair = new[] { first.ToLowerInvariant(), second.ToLowerInvariant() }.Order(StringComparer.Ordinal);
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', pair)));
        var percent = BitConverter.ToUInt32(hash, 0) % 101;
        var verdict = percent switch
        {
            >= 90 => "A match made in heaven!",
            >= 70 => "Looking good!",
            >= 40 => "There's potential.",
            >= 15 => "It's complicated.",
            _ => "Maybe just friends.",
        };
        return Ok($"💘 {first} and {second} are {percent}% compatible. {verdict}");
    }

    [GeneratedRegex(@"^(?<count>\d{1,4})?[dDwW](?<sides>\d{1,8})(?<modifier>[+-]\d{1,6})?$")]
    private static partial Regex DiceRegex();
}
