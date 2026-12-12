using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class CurrencyControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    // The fake's rates per 1 EUR: USD 1.25, GBP 0.8, JPY 160

    private static async Task<(HttpStatusCode Status, string Body)> Get(HttpClient client, string? amount, string? from, string? to)
    {
        var query = new Dictionary<string, string?>();
        if (amount is not null) query["amount"] = amount;
        if (from is not null) query["from"] = from;
        if (to is not null) query["to"] = to;
        var response = await client.GetAsync(QueryHelpers.AddQueryString("/api/currency/convert", query));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("100", "EUR", "USD", "100 EUR = 125 USD")]
    [InlineData("100", "usd", "gbp", "100 USD = 64 GBP")]
    [InlineData("1", "JPY", "EUR", "1 JPY = 0.00625 EUR")]
    [InlineData(null, "GBP", "JPY", "1 GBP = 200 JPY")]
    [InlineData("12.3449", "EUR", "EUR", "12.34 EUR = 12.34 EUR")]
    public async Task Converts(string? amount, string from, string to, string expected)
    {
        Assert.Equal((HttpStatusCode.OK, expected), await Get(_client, amount, from, to));
    }

    [Theory]
    [InlineData("1", "EURO", "USD", "Please specify from and to as three-letter currency codes, e.g. from=EUR&to=USD.")]
    [InlineData("1", "EUR", null, "Please specify from and to as three-letter currency codes, e.g. from=EUR&to=USD.")]
    [InlineData("1", "XYZ", "USD", "Unknown currency 'XYZ'. Supported: EUR, GBP, JPY, USD.")]
    [InlineData("1e15", "EUR", "USD", "The amount must be between -1,000,000,000,000 and 1,000,000,000,000.")]
    public async Task InvalidInput_ReturnsBadRequest(string? amount, string? from, string? to, string expected)
    {
        Assert.Equal((HttpStatusCode.BadRequest, expected), await Get(_client, amount, from, to));
    }

    [Fact]
    public async Task Rates_AreFetchedOnlyOncePerHour()
    {
        await Get(_client, "1", "EUR", "USD");
        await Get(_client, "2", "EUR", "GBP");

        Assert.Single(factory.External.Requests, uri => uri.Host == "api.frankfurter.dev");
    }
}

/// <summary>Outage handling; each test gets its own API instance, as the exchange rates are cached per instance.</summary>
public class CurrencyOutageTests
{
    private const string Unavailable = "The currency service is currently unavailable. Please try again later.";

    private static async Task<(HttpStatusCode, string)> Convert(HttpClient client)
    {
        var response = await client.GetAsync("/api/currency/convert?amount=100&from=EUR&to=USD");
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(FakeExternalHandler.Outage.ServerError)]
    [InlineData(FakeExternalHandler.Outage.NetworkError)]
    [InlineData(FakeExternalHandler.Outage.Garbage)]
    public async Task WithoutKnownRates_ReturnsServiceUnavailable(FakeExternalHandler.Outage outage)
    {
        await using var factory = new ApiFactory();
        factory.External.Down = outage;

        Assert.Equal((HttpStatusCode.ServiceUnavailable, Unavailable), await Convert(factory.CreateClient()));
    }

    [Fact]
    public async Task RecoversOnceTheServiceIsBack()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        factory.External.Down = FakeExternalHandler.Outage.ServerError;
        await Convert(client);

        factory.External.Down = FakeExternalHandler.Outage.None;

        Assert.Equal((HttpStatusCode.OK, "100 EUR = 125 USD"), await Convert(client));
    }

    [Fact]
    public async Task DuringOutage_LastKnownRatesAreUsedForUpToThreeDays()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await Convert(client);
        factory.External.Down = FakeExternalHandler.Outage.NetworkError;

        factory.Clock.UtcNow += TimeSpan.FromHours(2);
        Assert.Equal((HttpStatusCode.OK, "100 EUR = 125 USD"), await Convert(client));

        factory.Clock.UtcNow += TimeSpan.FromDays(3);
        Assert.Equal((HttpStatusCode.ServiceUnavailable, Unavailable), await Convert(client));
    }

    [Fact]
    public async Task Rates_AreRefreshedAfterAnHour()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await Convert(client);
        factory.External.Rates = new() { ["USD"] = 1.5m };

        factory.Clock.UtcNow += TimeSpan.FromMinutes(30);
        Assert.Equal((HttpStatusCode.OK, "100 EUR = 125 USD"), await Convert(client));

        factory.Clock.UtcNow += TimeSpan.FromMinutes(31);
        Assert.Equal((HttpStatusCode.OK, "100 EUR = 150 USD"), await Convert(client));
    }
}
