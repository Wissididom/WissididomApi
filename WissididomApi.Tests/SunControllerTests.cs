using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class SunControllerTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public SunControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        Place("berlin", "Berlin", "Germany", 52.52, 13.41, "2026-12-12T08:07", "2026-12-12T15:52", 27849.85);
        Place("longyearbyen", "Longyearbyen", "Svalbard and Jan Mayen", 78.22, 15.65, "2026-12-12T00:00", "2026-12-12T00:00", 0);
        Place("mcmurdo", "McMurdo Station", "Antarctica", -77.85, 166.67, "2026-12-12T00:00", "2026-12-12T00:00", 86400);
    }

    private void Place(string key, string name, string country, double latitude, double longitude, string sunrise, string sunset, double daylight)
    {
        _factory.External.Places[key] = new(name, country, latitude, longitude);
        _factory.External.Json(
            $"https://api.open-meteo.com/v1/forecast?latitude={latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
            $"&longitude={longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
            "&daily=sunrise,sunset,daylight_duration&timezone=auto&forecast_days=1",
            new { daily = new { time = new[] { "2026-12-12" }, sunrise = new[] { sunrise }, sunset = new[] { sunset }, daylight_duration = new[] { daylight } } });
    }

    private async Task<(HttpStatusCode, string)> Get(string? location, string? format = null)
    {
        var query = new Dictionary<string, string?> { ["location"] = location, ["format"] = format };
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/sun", query.Where(q => q.Value is not null)));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ReturnsSunriseSunsetAndDaylight()
    {
        Assert.Equal((HttpStatusCode.OK, "Berlin, Germany: sunrise 08:07, sunset 15:52 (7 hours, 44 minutes of daylight)"), await Get("Berlin"));
    }

    [Fact]
    public async Task CustomTimeFormat()
    {
        Assert.Equal((HttpStatusCode.OK, "Berlin, Germany: sunrise 8:07 AM, sunset 3:52 PM (7 hours, 44 minutes of daylight)"),
            await Get("berlin", "h:mm tt"));
    }

    [Fact]
    public async Task PolarNight()
    {
        Assert.Equal((HttpStatusCode.OK, "Longyearbyen, Svalbard and Jan Mayen: polar night, the sun doesn't rise today."), await Get("Longyearbyen"));
    }

    [Fact]
    public async Task MidnightSun()
    {
        Assert.Equal((HttpStatusCode.OK, "McMurdo Station, Antarctica: midnight sun, the sun doesn't set today."), await Get("McMurdo"));
    }

    [Theory]
    [InlineData(null, null, HttpStatusCode.BadRequest, "Please specify a location.")]
    [InlineData("Atlantis", null, HttpStatusCode.NotFound, "Location 'Atlantis' not found.")]
    [InlineData("Berlin", "%", HttpStatusCode.BadRequest, "'%' is not a valid time format, e.g. HH:mm or h:mm tt.")]
    public async Task InvalidInput(string? location, string? format, HttpStatusCode status, string expected)
    {
        Assert.Equal((status, expected), await Get(location, format));
    }

    [Fact]
    public async Task Outage_ReturnsServiceUnavailable()
    {
        _factory.External.Down = FakeExternalHandler.Outage.NetworkError;
        try
        {
            Assert.Equal((HttpStatusCode.ServiceUnavailable, "The sunrise service is currently unavailable. Please try again later."),
                await Get("Somewhere New"));
        }
        finally
        {
            _factory.External.Down = FakeExternalHandler.Outage.None;
        }
    }
}
