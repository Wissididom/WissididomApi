using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class HolidaysControllerTests : IClassFixture<ApiFactory>
{
    private const string Api = "https://date.nager.at/api/v3/";
    private readonly HttpClient _client;

    // ApiFactory.Now is 2026-12-12
    public HolidaysControllerTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
        factory.External.Json($"{Api}AvailableCountries", new[]
        {
            new { countryCode = "DE", name = "Germany" },
            new { countryCode = "US", name = "United States" },
            new { countryCode = "NZ", name = "New Zealand" },
        });
        factory.External.Json($"{Api}NextPublicHolidays/DE", new object[]
        {
            Holiday("2026-12-11", "Yesterday's Day", "Gestern", true), // already past, e.g. from a cached response
            Holiday("not a date", "Broken Day", "Kaputt", true), // malformed entries are skipped
            Holiday("2026-12-25", "Christmas Day", "Erster Weihnachtstag", true),
            Holiday("2026-12-26", "St. Stephen's Day", "Zweiter Weihnachtstag", true),
            Holiday("2027-01-01", "New Year's Day", "Neujahr", true),
            Holiday("2027-01-06", "Epiphany", "Heilige Drei Könige", false, ["DE-BW", "DE-BY", "DE-ST"]),
            new { date = "2027-01-07", localName = "Bank thing", name = "Bank Holiday", global = true, counties = (string[]?)null, types = new[] { "Bank" } },
        });
        factory.External.Json($"{Api}NextPublicHolidays/US", new[] { Holiday("2026-12-12", "Test Day", "Test Day", true), Holiday("2026-12-13", "Other Day", "Other Day", true) });
        factory.External.Json($"{Api}NextPublicHolidays/NZ", Array.Empty<object>());
    }

    private static object Holiday(string date, string name, string localName, bool global, string[]? counties = null) =>
        new { date, localName, name, global, counties, types = new[] { "Public" } };

    private async Task<(HttpStatusCode, string)> Get(Dictionary<string, string?> query)
    {
        var response = await _client.GetAsync(QueryHelpers.AddQueryString("/api/holidays/next", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("DE")]
    [InlineData("de")]
    [InlineData("germany")]
    public async Task NextHoliday(string country)
    {
        Assert.Equal((HttpStatusCode.OK, "Next public holiday in Germany: Christmas Day (Erster Weihnachtstag) on Fri, 25 Dec 2026 (in 13 days)"),
            await Get(new() { ["country"] = country }));
    }

    [Fact]
    public async Task SeveralHolidays_MarkRegionalOnes_AndSkipNonPublicOnes()
    {
        Assert.Equal((HttpStatusCode.OK, "Next public holidays in Germany: Christmas Day (Erster Weihnachtstag) on Fri, 25 Dec 2026 (in 13 days); " +
                                         "St. Stephen's Day (Zweiter Weihnachtstag) on Sat, 26 Dec 2026 (in 14 days); " +
                                         "New Year's Day (Neujahr) on Fri, 1 Jan 2027 (in 20 days); " +
                                         "Epiphany (Heilige Drei Könige) on Wed, 6 Jan 2027 (in 25 days, only in DE-BW, DE-BY, DE-ST)"),
            await Get(new() { ["country"] = "DE", ["count"] = "5" }));
    }

    [Fact]
    public async Task Region_FiltersRegionalHolidays()
    {
        var (_, bavaria) = await Get(new() { ["country"] = "DE", ["region"] = "de-by", ["count"] = "5" });
        var (_, berlin) = await Get(new() { ["country"] = "DE", ["region"] = "DE-BE", ["count"] = "5" });

        Assert.StartsWith("Next public holidays in Germany (DE-BY): ", bavaria);
        Assert.EndsWith("Epiphany (Heilige Drei Könige) on Wed, 6 Jan 2027 (in 25 days)", bavaria);
        Assert.DoesNotContain("Epiphany", berlin);
    }

    [Fact]
    public async Task HolidayToday_AndTomorrow()
    {
        Assert.Equal((HttpStatusCode.OK, "Today is a public holiday in United States: Test Day on Sat, 12 Dec 2026 (today)"),
            await Get(new() { ["country"] = "US" }));
        Assert.Equal((HttpStatusCode.OK, "Next public holidays in United States: Test Day on Sat, 12 Dec 2026 (today); Other Day on Sun, 13 Dec 2026 (tomorrow)"),
            await Get(new() { ["country"] = "US", ["count"] = "2" }));
    }

    [Fact]
    public async Task NoUpcomingHolidays()
    {
        Assert.Equal((HttpStatusCode.OK, "No upcoming public holidays known for New Zealand."), await Get(new() { ["country"] = "NZ" }));
    }

    [Theory]
    [InlineData(null, null, null, HttpStatusCode.BadRequest, "Please specify a country, e.g. country=DE or country=Germany.")]
    [InlineData("DE", null, "6", HttpStatusCode.BadRequest, "count must be between 1 and 5.")]
    [InlineData("XX", null, null, HttpStatusCode.NotFound, "No holiday data for 'XX'. Use a two-letter country code like DE or US.")]
    [InlineData("../../x", null, null, HttpStatusCode.NotFound, "No holiday data for '../../x'. Use a two-letter country code like DE or US.")]
    [InlineData("DE", "US-CA", null, HttpStatusCode.BadRequest, "region must be a region code of Germany like DE-XX.")]
    [InlineData("DE", "Bavaria", null, HttpStatusCode.BadRequest, "region must be a region code of Germany like DE-XX.")]
    public async Task InvalidInput(string? country, string? region, string? count, HttpStatusCode status, string expected)
    {
        Assert.Equal((status, expected), await Get(new() { ["country"] = country, ["region"] = region, ["count"] = count }));
    }

    [Fact]
    public async Task Outage_ReturnsServiceUnavailable()
    {
        await using var factory = new ApiFactory();
        factory.External.Down = FakeExternalHandler.Outage.Garbage;

        var response = await factory.CreateClient().GetAsync("/api/holidays/next?country=DE");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("The holiday service is currently unavailable. Please try again later.", await response.Content.ReadAsStringAsync());
    }
}
