using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class RandomControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(HttpStatusCode Status, string Body)> Get(string endpoint, Dictionary<string, string?>? query = null)
    {
        var response = await _client.GetAsync(QueryHelpers.AddQueryString($"/api/random/{endpoint}", query ?? []));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Dice_DefaultsToOneD6()
    {
        for (var i = 0; i < 20; i++)
        {
            var (status, body) = await Get("dice");

            Assert.Equal(HttpStatusCode.OK, status);
            var match = Regex.Match(body, @"^🎲 1d6: (\d+)$");
            Assert.True(match.Success, body);
            Assert.InRange(int.Parse(match.Groups[1].Value), 1, 6);
        }
    }

    [Fact]
    public async Task Dice_ShowsEveryRollAndTheTotal()
    {
        var (status, body) = await Get("dice", new() { ["roll"] = "3d8+2" });

        Assert.Equal(HttpStatusCode.OK, status);
        var match = Regex.Match(body, @"^🎲 3d8\+2: \[(\d+), (\d+), (\d+)\] \+ 2 = (\d+)$");
        Assert.True(match.Success, body);
        var rolls = Enumerable.Range(1, 3).Select(i => int.Parse(match.Groups[i].Value)).ToArray();
        Assert.All(rolls, r => Assert.InRange(r, 1, 8));
        Assert.Equal(rolls.Sum() + 2, int.Parse(match.Groups[4].Value));
    }

    [Fact]
    public async Task Dice_WithNegativeModifier()
    {
        var (_, body) = await Get("dice", new() { ["roll"] = "d20-3" });

        var match = Regex.Match(body, @"^🎲 1d20-3: \[(\d+)\] - 3 = (-?\d+)$");
        Assert.True(match.Success, body);
        Assert.Equal(int.Parse(match.Groups[1].Value) - 3, int.Parse(match.Groups[2].Value));
    }

    [Theory]
    [InlineData("banana", "Use dice notation like d20, 2d6 or 3d8+2.")]
    [InlineData("0d6", "You can roll between 1 and 100 dice.")]
    [InlineData("101d6", "You can roll between 1 and 100 dice.")]
    [InlineData("1d1", "Dice need between 2 and 1000000 sides.")]
    [InlineData("1d99999999", "Dice need between 2 and 1000000 sides.")]
    [InlineData("99999999999d6", "Use dice notation like d20, 2d6 or 3d8+2.")]
    public async Task Dice_WithInvalidNotation_ReturnsBadRequest(string roll, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get("dice", new() { ["roll"] = roll }));
    }

    [Fact]
    public async Task Coin_ReturnsHeadsOrTails()
    {
        var (status, body) = await Get("coin");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(body, new[] { "Heads", "Tails" });
    }

    [Fact]
    public async Task EightBall_ReturnsAnAnswer()
    {
        var (status, body) = await Get("8ball");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(string.IsNullOrWhiteSpace(body));
    }

    [Fact]
    public async Task Pick_ReturnsOneOfTheOptions()
    {
        var (status, body) = await Get("pick", new() { ["options"] = "pizza, sushi ,tacos,," });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(body, new[] { "pizza", "sushi", "tacos" });
    }

    [Fact]
    public async Task Pick_WithCustomSeparator()
    {
        var (_, body) = await Get("pick", new() { ["options"] = "yes, really|no, never", ["separator"] = "|" });

        Assert.Contains(body, new[] { "yes, really", "no, never" });
    }

    [Theory]
    [InlineData(null, "Please specify options, e.g. options=pizza,sushi,tacos.")]
    [InlineData(" , ,", "Please specify at least one option.")]
    public async Task Pick_WithoutOptions_ReturnsBadRequest(string? options, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get("pick", new() { ["options"] = options }));
    }

    [Fact]
    public async Task Pick_WithTooManyOptions_ReturnsBadRequest()
    {
        var options = string.Join(',', Enumerable.Range(0, 101));

        Assert.Equal((HttpStatusCode.BadRequest, "Please specify at most 100 options."),
            await Get("pick", new() { ["options"] = options }));
    }

    [Fact]
    public async Task Number_IsWithinRange()
    {
        for (var i = 0; i < 20; i++)
        {
            var (status, body) = await Get("number", new() { ["min"] = "-5", ["max"] = "5" });

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.InRange(long.Parse(body), -5, 5);
        }
    }

    [Fact]
    public async Task Number_DefaultsToOneToHundred()
    {
        var (_, body) = await Get("number");

        Assert.InRange(long.Parse(body), 1, 100);
    }

    [Fact]
    public async Task Number_WithEqualBounds_ReturnsThatNumber()
    {
        Assert.Equal((HttpStatusCode.OK, "7"), await Get("number", new() { ["min"] = "7", ["max"] = "7" }));
    }

    [Theory]
    [InlineData("10", "1", "min must not be greater than max.")]
    [InlineData("1", "9223372036854775807", "max must be less than 9223372036854775807.")]
    public async Task Number_WithInvalidRange_ReturnsBadRequest(string min, string max, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get("number", new() { ["min"] = min, ["max"] = max }));
    }

    [Fact]
    public async Task Love_IsStableAndIgnoresOrderCaseAndAt()
    {
        var (status, first) = await Get("love", new() { ["a"] = "Alice", ["b"] = "Bob" });
        var (_, again) = await Get("love", new() { ["a"] = "@bob", ["b"] = "ALICE" });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Matches(@"^💘 Alice and Bob are (\d{1,3})% compatible\. .+$", first);
        Assert.Equal(Regex.Match(first, @"(\d+)%").Value, Regex.Match(again, @"(\d+)%").Value);
    }

    [Fact]
    public async Task Love_SamePerson()
    {
        Assert.Equal((HttpStatusCode.OK, "💘 Alice loves themselves 100%. Self-love is important!"),
            await Get("love", new() { ["a"] = "Alice", ["b"] = "@alice" }));
    }

    [Theory]
    [InlineData(null, "Bob", "Please specify two names as a and b.")]
    [InlineData("@", "Bob", "Please specify two names as a and b.")]
    public async Task Love_WithMissingName_ReturnsBadRequest(string? a, string b, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get("love", new() { ["a"] = a, ["b"] = b }));
    }
}
