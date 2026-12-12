using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class UnitsControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(HttpStatusCode Status, string Body)> Convert(string? value, string? from, string? to, string? decimals = null)
    {
        var query = new Dictionary<string, string?>();
        if (value is not null) query["value"] = value;
        if (from is not null) query["from"] = from;
        if (to is not null) query["to"] = to;
        if (decimals is not null) query["decimals"] = decimals;
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/units/convert", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("10", "km", "mi", "10 km = 6.21 mi")]
    [InlineData("6", "feet", "cm", "6 ft = 182.88 cm")]
    [InlineData("1", "mm", "mi", "1 mm = 0.000000621 mi")] // small values keep significant digits
    [InlineData("100", "kg", "lbs", "100 kg = 220.46 lb")]
    [InlineData("12", "oz", "g", "12 oz = 340.19 g")]
    [InlineData("2", "l", "gal", "2 l = 0.528 gal")]
    [InlineData("100", "km/h", "mph", "100 km/h = 62.14 mph")]
    [InlineData("100", "c", "f", "100 °C = 212 °F")]
    [InlineData("-40", "fahrenheit", "celsius", "-40 °F = -40 °C")]
    [InlineData("0", "K", "C", "0 K = -273.15 °C")]
    [InlineData("1", "GiB", "MB", "1 GiB = 1073.74 MB")]
    [InlineData("1.5", "m", "ft", "1.5 m = 4.92 ft")]
    public async Task ConvertsBetweenCompatibleUnits(string value, string from, string to, string expected)
    {
        var (status, body) = await Convert(value, from, to);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Decimals_CanBeChanged()
    {
        Assert.Equal((HttpStatusCode.OK, "10 km = 6.2137 mi"), await Convert("10", "km", "mi", "4"));
    }

    [Theory]
    [InlineData(null, "km", "mi", "Please specify a numeric value.")]
    [InlineData("10", null, "mi", "Please specify from and to.")]
    [InlineData("10", "km", "parsec", "Unknown unit 'parsec'.")]
    [InlineData("10", "km", "kg", "Can't convert length (km) to mass (kg).")]
    public async Task InvalidInput_ReturnsBadRequest(string? value, string? from, string? to, string expected)
    {
        var (status, body) = await Convert(value, from, to);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(expected, body);
    }
}
