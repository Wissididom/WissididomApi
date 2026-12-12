using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class RateLimitingTests
{
    [Fact]
    public async Task RequestsOverTheLimit_GetTooManyRequests()
    {
        await using var factory = new LimitedApiFactory(3);
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/random/coin")).StatusCode);
        var rejected = await client.GetAsync("/api/random/coin");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("Too many requests. Please slow down.", await rejected.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HealthCheck_IsNotRateLimited()
    {
        await using var factory = new LimitedApiFactory(1);
        var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var response = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task ZeroDisablesTheLimit()
    {
        await using var factory = new LimitedApiFactory(0);
        var client = factory.CreateClient();

        for (var i = 0; i < 20; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/random/coin")).StatusCode);
    }

    [Fact]
    public async Task ForwardedFor_FromUntrustedClient_IsIgnored()
    {
        // A client on the internet can't escape the limit by sending a different X-Forwarded-For each time
        await using var factory = new LimitedApiFactory(3, IPAddress.Parse("198.51.100.7"));

        var statuses = await SendWithDistinctForwardedFor(factory.CreateClient(), 4);

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task ForwardedFor_FromLocalReverseProxy_IsUsedAsClientIp()
    {
        // Behind a reverse proxy on the same machine, every real client gets their own limit
        await using var factory = new LimitedApiFactory(3, IPAddress.Loopback);

        var statuses = await SendWithDistinctForwardedFor(factory.CreateClient(), 4);

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.OK, status));
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "172.18.0.5")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "172.18.0.0/16")]
    public async Task ForwardedFor_FromConfiguredProxy_IsUsedAsClientIp(string key, string value)
    {
        // e.g. a Pangolin Newt container on a Docker network
        await using var factory = new LimitedApiFactory(3, IPAddress.Parse("172.18.0.5"), (key, value));

        var statuses = await SendWithDistinctForwardedFor(factory.CreateClient(), 4);

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.OK, status));
    }

    [Fact]
    public async Task ForwardedFor_FromProxyOutsideConfiguredNetwork_IsIgnored()
    {
        await using var factory = new LimitedApiFactory(3, IPAddress.Parse("172.19.0.5"),
            ("ForwardedHeaders:KnownNetworks:0", "172.18.0.0/16"));

        var statuses = await SendWithDistinctForwardedFor(factory.CreateClient(), 4);

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "not-an-ip", "'not-an-ip' is not an IP address.")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "172.18.0.0", "'172.18.0.0' is not a CIDR range like 172.18.0.0/16.")]
    public async Task InvalidProxyConfiguration_FailsAtStartup(string key, string value, string expected)
    {
        await using var factory = new LimitedApiFactory(3, null, (key, value));

        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains(expected, error.ToString());
    }

    private static async Task<List<HttpStatusCode>> SendWithDistinctForwardedFor(HttpClient client, int count)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < count; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/random/coin");
            request.Headers.Add("X-Forwarded-For", $"203.0.113.{i}");
            statuses.Add((await client.SendAsync(request)).StatusCode);
        }
        return statuses;
    }

    private sealed class LimitedApiFactory(int permitLimit, IPAddress? remoteIp = null, params (string Key, string Value)[] settings)
        : ApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("RateLimiting:PermitLimit", permitLimit.ToString());
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            if (remoteIp is not null)
                builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpFilter(remoteIp)));
        }
    }

    /// <summary>The in-memory test server has no client IP; this sets one before any of the app's middleware runs.</summary>
    private sealed class RemoteIpFilter(IPAddress remoteIp) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = remoteIp;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
