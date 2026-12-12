using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using WissididomApi.Tests.Infrastructure;

namespace WissididomApi.Tests;

public class TelemetryTests
{
    /// <summary>An API instance whose traces and metrics are captured in memory.</summary>
    private sealed class TelemetryApiFactory(params (string Key, string Value)[] settings) : ApiFactory
    {
        public List<Activity> Activities { get; } = [];
        public List<Metric> Metrics { get; } = [];

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureTestServices(services =>
            {
                services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(Activities));
                services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddInMemoryExporter(Metrics));
            });
        }

        /// <summary>Server spans end just after the response is sent, so wait briefly for them.</summary>
        public async Task<List<Activity>> WaitForActivities(Func<Activity, bool> predicate)
        {
            for (var i = 0; i < 50; i++)
            {
                List<Activity> found;
                lock (Activities)
                    found = Activities.Where(predicate).ToList();
                if (found.Count > 0)
                    return found;
                await Task.Delay(20);
            }
            return [];
        }

        public long Sum(string metricName, string? tagKey = null, string? tagValue = null)
        {
            Services.GetRequiredService<MeterProvider>().ForceFlush();
            long sum = 0;
            foreach (var metric in Metrics.Where(m => m.Name == metricName))
            {
                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    var matches = tagKey is null;
                    foreach (var tag in point.Tags)
                        matches |= tag.Key == tagKey && Equals(tag.Value, tagValue);
                    if (matches)
                        sum += point.GetSumLong();
                }
            }
            return sum;
        }
    }

    [Fact]
    public async Task Requests_AreTracedWithTheirRoute()
    {
        await using var factory = new TelemetryApiFactory();

        await factory.CreateClient().GetAsync("/api/random/coin");

        var spans = await factory.WaitForActivities(a => a.Kind == ActivityKind.Server);
        Assert.Contains(spans, a => Equals(a.GetTagItem("http.route"), "api/random/coin"));
    }

    [Fact]
    public async Task HealthChecks_AreNotTraced()
    {
        await using var factory = new TelemetryApiFactory();

        await factory.CreateClient().GetAsync("/health");
        await factory.CreateClient().GetAsync("/api/random/coin");

        var spans = await factory.WaitForActivities(a => a.Kind == ActivityKind.Server);
        Assert.DoesNotContain(spans, a => Equals(a.GetTagItem("url.path"), "/health"));
    }

    [Fact]
    public async Task LegacyEndpointUse_IsCounted()
    {
        await using var factory = new TelemetryApiFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await client.GetAsync("/legacy/chat/settings?channelName=someone");
        await client.GetAsync("/legacy/chat/settings?channelName=someone");

        Assert.True(factory.Sum("wissididomapi.legacy.requests") >= 2);
    }

    [Fact]
    public async Task UpstreamFailures_AreCountedPerService()
    {
        await using var factory = new TelemetryApiFactory();
        factory.External.Down = FakeExternalHandler.Outage.ServerError;

        var response = await factory.CreateClient().GetAsync("/api/weather?location=Nowhere");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(factory.Sum("wissididomapi.upstream.failures", "service", "The weather service") >= 1);
    }

    [Fact]
    public async Task UnreachableCollector_DoesNotAffectTheApi()
    {
        // Nothing listens on port 9 (discard), so every export fails
        await using var factory = new TelemetryApiFactory(("OTEL_EXPORTER_OTLP_ENDPOINT", "http://127.0.0.1:9"));
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/random/coin")).StatusCode);
        Services(factory).GetRequiredService<TracerProvider>().ForceFlush(1000);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    private static IServiceProvider Services(WebApplicationFactory<Program> factory) => factory.Services;
}
