using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class WeatherControllerTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public WeatherControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        factory.External.Places["berlin"] = new("Berlin", "Germany", 52.52, 13.41);
        factory.External.WeatherByLatitude[52.52] = new(3.1, -0.9, 90, 61, 15);
    }

    private async Task<(HttpStatusCode Status, string Body)> Get(string? location, string? units = null)
    {
        var query = new Dictionary<string, string?>();
        if (location is not null) query["location"] = location;
        if (units is not null) query["units"] = units;
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/weather", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ReturnsCurrentWeather()
    {
        Assert.Equal(
            (HttpStatusCode.OK, "Berlin, Germany: 3.1 °C (feels like -0.9 °C), light rain, humidity 90%, wind 15 km/h"),
            await Get(" Berlin "));
    }

    [Fact]
    public async Task Imperial_RequestsImperialUnits()
    {
        var (status, body) = await Get("berlin", "imperial");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Berlin, Germany: 3.1 °F (feels like -0.9 °F), light rain, humidity 90%, wind 15 mph", body);
        Assert.Contains(_factory.External.Requests, uri =>
            uri.Host == "api.open-meteo.com" && uri.Query.Contains("temperature_unit=fahrenheit") && uri.Query.Contains("wind_speed_unit=mph"));
    }

    [Fact]
    public async Task UnknownLocation_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Location 'Atlantis' not found."), await Get("Atlantis"));
    }

    [Theory]
    [InlineData(null, null, "Please specify a location.")]
    [InlineData("berlin", "kelvin", "units must be 'metric' or 'imperial'.")]
    public async Task InvalidInput_ReturnsBadRequest(string? location, string? units, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get(location, units));
    }

    [Fact]
    public async Task LongLocation_ReturnsBadRequestWithoutCallingOpenMeteo()
    {
        var before = _factory.External.Requests.Count;

        Assert.Equal((HttpStatusCode.BadRequest, "The location must not be longer than 100 characters."),
            await Get(new string('a', 101)));
        Assert.Equal(before, _factory.External.Requests.Count);
    }

    [Fact]
    public async Task LocationIsEscapedInTheUpstreamRequest()
    {
        await Get("x&latitude=0");

        Assert.Contains(_factory.External.Requests, uri =>
            uri.Host == "geocoding-api.open-meteo.com" && uri.Query.Contains("name=x%26latitude%3D0"));
    }

    [Fact]
    public async Task Results_AreCached()
    {
        _factory.External.Places["hamburg"] = new("Hamburg", "Germany", 53.55, 9.99);
        _factory.External.WeatherByLatitude[53.55] = new(5, 2, 80, 3, 20);

        await Get("Hamburg");
        await Get("hamburg");

        Assert.Single(_factory.External.Requests, uri => uri.Host == "geocoding-api.open-meteo.com" && uri.Query.Contains("name=Hamburg"));
        Assert.Single(_factory.External.Requests, uri => uri.Host == "api.open-meteo.com" && uri.Query.Contains("latitude=53.55"));
    }

    [Theory]
    [InlineData(FakeExternalHandler.Outage.ServerError)]
    [InlineData(FakeExternalHandler.Outage.NetworkError)]
    [InlineData(FakeExternalHandler.Outage.Garbage)]
    public async Task Outage_ReturnsServiceUnavailable(FakeExternalHandler.Outage outage)
    {
        _factory.External.Down = outage;
        try
        {
            Assert.Equal(
                (HttpStatusCode.ServiceUnavailable, "The weather service is currently unavailable. Please try again later."),
                await Get($"somewhere {outage}"));
        }
        finally
        {
            _factory.External.Down = FakeExternalHandler.Outage.None;
        }
    }
}
