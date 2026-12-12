using System.Net;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class JokeControllerTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Flags = "?safe-mode&blacklistFlags=nsfw,religious,political,racist,sexist,explicit";
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<(HttpStatusCode, string)> Get(string url)
    {
        var response = await _client.GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SingleJoke()
    {
        factory.External.Json($"https://v2.jokeapi.dev/joke/Programming{Flags}",
            new { error = false, safe = true, type = "single", joke = "There are 10 kinds of people." });

        Assert.Equal((HttpStatusCode.OK, "There are 10 kinds of people."), await Get("/api/joke?category=Programming"));
    }

    [Fact]
    public async Task TwoPartJoke_DefaultsToAnyCategory()
    {
        factory.External.Json($"https://v2.jokeapi.dev/joke/Any{Flags}",
            new { error = false, safe = true, type = "twopart", setup = "Why does Santa have three gardens?", delivery = "So he can 'ho ho ho'!" });

        Assert.Equal((HttpStatusCode.OK, "Why does Santa have three gardens? … So he can 'ho ho ho'!"), await Get("/api/joke"));
    }

    [Fact]
    public async Task UnsafeJoke_IsNeverReturned()
    {
        factory.External.Json($"https://v2.jokeapi.dev/joke/Pun{Flags}",
            new { error = false, safe = false, type = "single", joke = "something offensive" });

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "The joke service is currently unavailable. Please try again later."),
            await Get("/api/joke?category=pun"));
    }

    [Fact]
    public async Task ApiError_ReturnsServiceUnavailable()
    {
        factory.External.Json($"https://v2.jokeapi.dev/joke/Spooky{Flags}", new { error = true, message = "No matching joke found" });

        Assert.Equal((HttpStatusCode.ServiceUnavailable, "The joke service is currently unavailable. Please try again later."),
            await Get("/api/joke?category=spooky"));
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("nsfw")]
    public async Task OtherCategories_AreRejected(string category)
    {
        Assert.Equal((HttpStatusCode.BadRequest, $"Unknown category '{category}'. Categories: any, misc, programming, pun, spooky, christmas."),
            await Get($"/api/joke?category={category}"));
    }
}
