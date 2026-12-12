using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

// The controller reads NEW_DOMAIN from the process environment, so these tests must not run in parallel with each other.
[Collection(nameof(LegacyChatControllerTests))]
[CollectionDefinition(nameof(LegacyChatControllerTests), DisableParallelization = true)]
public class LegacyChatControllerTests : IClassFixture<ApiFactory>, IDisposable
{
    private readonly string? _originalDomain = Environment.GetEnvironmentVariable("NEW_DOMAIN");
    private readonly HttpClient _client;

    public LegacyChatControllerTests(ApiFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public void Dispose() => Environment.SetEnvironmentVariable("NEW_DOMAIN", _originalDomain);

    [Fact]
    public async Task MissingChannelName_ReturnsBadRequest()
    {
        Environment.SetEnvironmentVariable("NEW_DOMAIN", "api.example.com");

        var response = await _client.GetAsync("/legacy/chat/settings");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Please specify a channelName!", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task NewDomainNotConfigured_ReturnsServerError()
    {
        Environment.SetEnvironmentVariable("NEW_DOMAIN", null);

        var response = await _client.GetAsync("/legacy/chat/settings?channelName=someone");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("NEW_DOMAIN is not configured.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ValidRequest_RedirectsPermanentlyToNewEndpoint()
    {
        Environment.SetEnvironmentVariable("NEW_DOMAIN", "api.example.com");

        var response = await _client.GetAsync("/legacy/chat/settings?channelName=some%20one");

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(
            new Uri("https://api.example.com/api/chat/settings?BroadcasterLogin=some%20one"),
            response.Headers.Location);
    }
}
