using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class MathControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(HttpStatusCode Status, string Body)> Evaluate(string expression, string? decimals = null)
    {
        var query = new Dictionary<string, string?> { ["expr"] = expression };
        if (decimals is not null) query["decimals"] = decimals;
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/math", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("2 + 2", "4")]
    [InlineData("2 + 3 * 4", "14")]
    [InlineData("(2 + 3) * 4", "20")]
    [InlineData("10 / 4", "2.5")]
    [InlineData("10 % 4", "2")]
    [InlineData("2 ^ 10", "1024")]
    [InlineData("2 ^ 3 ^ 2", "512")] // right-associative
    [InlineData("-2 ^ 2", "-4")]
    [InlineData("--3", "3")]
    [InlineData("3 × 4 ÷ 2", "6")]
    [InlineData("1.5e3 + 1", "1501")]
    [InlineData("sqrt(16) + abs(-3)", "7")]
    [InlineData("round(2.5) + floor(1.9) + ceil(1.1)", "6")]
    [InlineData("round(3.14159, 2)", "3.14")]
    [InlineData("max(1, 7, 3) - min(4, 2)", "5")]
    [InlineData("log(1000) + ln(e) + log(8, 2)", "7")]
    [InlineData("sin(pi / 2)", "1")]
    [InlineData("pi", "3.141593")]
    [InlineData("1 / 3", "0.333333")]
    [InlineData("0.1 + 0.2", "0.3")]
    public async Task ValidExpressions_AreEvaluated(string expression, string expected)
    {
        var (status, body) = await Evaluate(expression);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Decimals_CanBeChanged()
    {
        Assert.Equal((HttpStatusCode.OK, "3.14"), await Evaluate("pi", "2"));
        Assert.Equal((HttpStatusCode.OK, "3"), await Evaluate("pi", "0"));
    }

    [Theory]
    [InlineData("", "Please specify an expression.")]
    [InlineData("1 / 0", "The result is not a finite number. Did you divide by zero?")]
    [InlineData("10 ^ 400", "The result is not a finite number. Did you divide by zero?")]
    [InlineData("2 +", "Unexpected end of expression.")]
    [InlineData("(1 + 2", "Expected ')' at the end of the expression.")]
    [InlineData("1 + 2)", "Unexpected ')' at position 6.")]
    [InlineData("foo(1)", "Unknown function or constant 'foo'.")]
    [InlineData("sqrt(1, 2)", "Wrong number of arguments for 'sqrt'.")]
    [InlineData("1.2.3", "'1.2.3' is not a valid number.")]
    [InlineData("2 $ 3", "Unexpected '$' at position 3.")]
    [InlineData("2e", "Unexpected 'e' at position 2.")] // no implicit multiplication
    [InlineData("System.IO.File.Delete(\"x\")", "Unknown function or constant 'System'.")]
    public async Task InvalidExpressions_ReturnBadRequest(string expression, string expected)
    {
        var (status, body) = await Evaluate(expression);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task DeeplyNestedExpression_IsRejectedInsteadOfOverflowingTheStack()
    {
        var (status, body) = await Evaluate(new string('(', 100) + "1" + new string(')', 100));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("The expression is nested too deeply.", body);
    }

    [Fact]
    public async Task ManyUnaryMinuses_AreRejectedInsteadOfOverflowingTheStack()
    {
        var (status, body) = await Evaluate(new string('-', 200) + "1");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("The expression is nested too deeply.", body);
    }

    [Fact]
    public async Task LongExpression_IsRejected()
    {
        var (status, body) = await Evaluate(string.Join("+", Enumerable.Repeat("1", 200)));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("The expression must not be longer than 256 characters.", body);
    }
}
