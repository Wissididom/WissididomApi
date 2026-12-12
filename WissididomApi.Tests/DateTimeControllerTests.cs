using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class DateTimeControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(HttpStatusCode Status, string Body)> Get(string endpoint, params (string Key, string Value)[] query)
    {
        var url = QueryHelpers.AddQueryString($"/api/datetime/{endpoint}",
            query.Select(q => new KeyValuePair<string, string?>(q.Key, q.Value)));
        var response = await _client.GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    // custom input format, time zone conversion, default output (iso)
    [InlineData("24.12.2026 18:30", "dd.MM.yyyy HH:mm", null, null, "Europe/Berlin", "UTC", "2026-12-24T17:30:00.0000000+00:00")]
    // unix seconds in, localized custom format out
    [InlineData("1798133400", "unix", "dddd, dd. MMMM yyyy HH:mm", "de-DE", null, "Europe/Berlin", "Donnerstag, 24. Dezember 2026 18:30")]
    // unix milliseconds in, iso out
    [InlineData("1798133400000", "unixms", "iso", null, null, null, "2026-12-24T17:30:00.0000000+00:00")]
    // explicit offset in the input wins over fromTimeZone
    [InlineData("2026-12-24T18:30:00+01:00", null, "unix", null, "America/New_York", null, "1798133400")]
    [InlineData("2026-12-24T18:30:00+01:00", null, "unixms", null, null, null, "1798133400000")]
    [InlineData("2026-12-24T18:30:00+01:00", "iso", null, null, null, "America/New_York", "2026-12-24T12:30:00.0000000-05:00")]
    // toTimeZone defaults to fromTimeZone
    [InlineData("2026-12-24T17:30:00Z", null, "dd.MM.yyyy HH:mm zzz", null, "Europe/Berlin", null, "24.12.2026 18:30 +01:00")]
    // value without offset is interpreted in fromTimeZone (summer time)
    [InlineData("2026-07-01 12:00", null, "unix", null, "Europe/Berlin", null, "1782900000")]
    // lenient parsing with a culture
    [InlineData("24.12.2026", null, "yyyy-MM-dd", "de-DE", null, null, "2026-12-24")]
    public async Task Convert_ReturnsConvertedValue(string value, string? from, string? to, string? culture,
        string? fromTimeZone, string? toTimeZone, string expected)
    {
        var query = new List<(string, string)> { ("value", value) };
        if (from is not null) query.Add(("from", from));
        if (to is not null) query.Add(("to", to));
        if (culture is not null) query.Add(("culture", culture));
        if (fromTimeZone is not null) query.Add(("fromTimeZone", fromTimeZone));
        if (toTimeZone is not null) query.Add(("toTimeZone", toTimeZone));

        var (status, body) = await Get("convert", query.ToArray());

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Convert_WithoutValue_ReturnsBadRequest()
    {
        var (status, body) = await Get("convert");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("The Value field is required.", body);
    }

    [Theory]
    [InlineData("garbage", null, null, null, "Could not parse 'garbage' as a date/time.")]
    [InlineData("2026-12-24", "dd.MM.yyyy", null, null, "Could not parse '2026-12-24' using format 'dd.MM.yyyy'.")]
    [InlineData("abc", "unix", null, null, "'abc' is not a valid unix timestamp (seconds).")]
    [InlineData("abc", "unixms", null, null, "'abc' is not a valid unix timestamp (milliseconds).")]
    [InlineData("2026-12-24", null, "xx-nope", null, "Unknown culture 'xx-nope'.")]
    [InlineData("2026-12-24", null, null, "Mars/Base", "Unknown time zone 'Mars/Base'.")]
    public async Task Convert_WithInvalidInput_ReturnsBadRequestWithMessage(string value, string? from, string? culture,
        string? timeZone, string expected)
    {
        var query = new List<(string, string)> { ("value", value) };
        if (from is not null) query.Add(("from", from));
        if (culture is not null) query.Add(("culture", culture));
        if (timeZone is not null) query.Add(("toTimeZone", timeZone));

        var (status, body) = await Get("convert", query.ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Weekday_WithoutDate_UsesCurrentUtcDate()
    {
        var (status, body) = await Get("weekday");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Saturday", body);
    }

    [Fact]
    public async Task Weekday_WithoutDate_UsesCurrentDateInTimeZone()
    {
        // ApiFactory.Now is 23:30 UTC on Saturday, which is already Sunday in Berlin
        var (status, body) = await Get("weekday", ("timeZone", "Europe/Berlin"), ("culture", "de-DE"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Sonntag", body);
    }

    [Theory]
    [InlineData("2026-12-24", null, null, "Thursday")]
    [InlineData("2026-12-24", null, "de-DE", "Donnerstag")]
    [InlineData("24/12/2026", "dd/MM/yyyy", null, "Thursday")]
    [InlineData("1798156800", "unix", null, "Friday")] // 2026-12-25T00:00:00Z
    public async Task Weekday_OfGivenDate(string date, string? format, string? culture, string expected)
    {
        var query = new List<(string, string)> { ("date", date) };
        if (format is not null) query.Add(("format", format));
        if (culture is not null) query.Add(("culture", culture));

        var (status, body) = await Get("weekday", query.ToArray());

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, body);
    }

    [Theory]
    [InlineData("date", "not a date", "Could not parse 'not a date' as a date/time.")]
    [InlineData("culture", "xx-nope", "Unknown culture 'xx-nope'.")]
    [InlineData("timeZone", "Mars/Base", "Unknown time zone 'Mars/Base'.")]
    public async Task Weekday_WithInvalidInput_ReturnsBadRequestWithMessage(string key, string value, string expected)
    {
        var (status, body) = await Get("weekday", (key, value));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(expected, body);
    }

    [Theory]
    [InlineData(null, null, null, "Saturday, 12 December 2026 23:30:00")]
    [InlineData("Asia/Tokyo", "HH:mm", null, "08:30")]
    [InlineData("Europe/Berlin", "dddd HH:mm", "de-DE", "Sonntag 00:30")]
    [InlineData("America/New_York", "iso", null, "2026-12-12T18:30:00.0000000-05:00")]
    public async Task Now_ReturnsCurrentTimeInTimeZone(string? timeZone, string? format, string? culture, string expected)
    {
        var query = new List<(string, string)>();
        if (timeZone is not null) query.Add(("timeZone", timeZone));
        if (format is not null) query.Add(("format", format));
        if (culture is not null) query.Add(("culture", culture));

        var (status, body) = await Get("now", query.ToArray());

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Now_WithUnknownTimeZone_ReturnsBadRequest()
    {
        var (status, body) = await Get("now", ("timeZone", "Mars/Base"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Unknown time zone 'Mars/Base'.", body);
    }

    [Theory]
    // ApiFactory.Now is 2026-12-12T23:30:00Z
    [InlineData("2026-12-24T18:00:00Z", null, null, null, "1 week, 4 days, 18 hours")]
    [InlineData("2026-12-24T18:00:00Z", null, null, "1", "1 week")]
    [InlineData("2026-12-13 00:30", null, "Europe/Berlin", null, "now")]
    [InlineData("2026-12-25", null, "Europe/Berlin", "2", "1 week, 4 days")] // 11 days, 23.5 hours
    [InlineData("01.01.2027 00:00", "dd.MM.yyyy HH:mm", "UTC", null, "2 weeks, 5 days, 30 minutes")]
    [InlineData("2026-12-12T20:00:00Z", null, null, null, "3 hours, 30 minutes ago")]
    public async Task Until_ReturnsCountdown(string date, string? format, string? timeZone, string? precision, string expected)
    {
        var query = new List<(string, string)> { ("date", date) };
        if (format is not null) query.Add(("format", format));
        if (timeZone is not null) query.Add(("timeZone", timeZone));
        if (precision is not null) query.Add(("precision", precision));

        var (status, body) = await Get("until", query.ToArray());

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, body);
    }

    [Theory]
    [InlineData(null, "Please specify date.")]
    [InlineData("soon", "Could not parse 'soon' as a date/time.")]
    public async Task Until_WithInvalidDate_ReturnsBadRequest(string? date, string expected)
    {
        var (status, body) = date is null ? await Get("until") : await Get("until", ("date", date));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Now_ForLocation_UsesItsTimeZone()
    {
        factory.External.Places["tokyo"] = new("Tokyo", "Japan", 35.69, 139.69, "Asia/Tokyo");

        var (status, body) = await Get("now", ("location", "Tokyo"), ("format", "HH:mm"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Tokyo, Japan: 08:30", body);
    }

    [Fact]
    public async Task Now_ForUnknownLocation_ReturnsNotFound()
    {
        Assert.Equal((HttpStatusCode.NotFound, "Location 'Atlantis' not found."), await Get("now", ("location", "Atlantis")));
    }

    [Fact]
    public async Task Now_WithTimeZoneAndLocation_ReturnsBadRequest()
    {
        Assert.Equal((HttpStatusCode.BadRequest, "Specify either timeZone or location, not both."),
            await Get("now", ("location", "Tokyo"), ("timeZone", "UTC")));
    }

    [Fact]
    public async Task Now_ForLocation_WhenGeocodingIsDown()
    {
        factory.External.Down = FakeExternalHandler.Outage.NetworkError;
        try
        {
            Assert.Equal((HttpStatusCode.ServiceUnavailable, "The location service is currently unavailable. Please try again later."),
                await Get("now", ("location", "Somewhere Else")));
        }
        finally
        {
            factory.External.Down = FakeExternalHandler.Outage.None;
        }
    }
}
