using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class OperationsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task OpenApiDocument_DescribesTheEndpoints()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"/api/twitch/uptime\"", document);
        Assert.Contains("\"/api/datetime/convert\"", document);
        Assert.Contains("\"/api/speedrun/wr\"", document);
    }

    [Fact]
    public async Task LegacyEndpoint_LogsUsageWithoutLettingClientsForgeLogLines()
    {
        var logs = new CapturingLoggerProvider();
        await using var logged = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var client = logged.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var previous = Environment.GetEnvironmentVariable("NEW_DOMAIN");
        Environment.SetEnvironmentVariable("NEW_DOMAIN", "api.example.com");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/legacy/chat/settings?channelName=someone%0Afake%20entry");
            request.Headers.TryAddWithoutValidation("User-Agent", "Nightbot-URL-Fetcher/0.0.3");
            var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("NEW_DOMAIN", previous);
        }

        var entry = Assert.Single(logs.Messages, m => m.StartsWith("Legacy endpoint used"));
        Assert.Equal("Legacy endpoint used for channel someone fake entry by Nightbot-URL-Fetcher/0.0.3", entry);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Logger(Messages);

        public void Dispose()
        {
        }

        private sealed class Logger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => messages.Enqueue(formatter(state, exception));
        }
    }
}
