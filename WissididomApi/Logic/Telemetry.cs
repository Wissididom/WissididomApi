using System.Diagnostics.Metrics;
using System.Reflection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace WissididomApi.Logic;

/// <summary>
/// OpenTelemetry traces, metrics and logs. Everything is collected in-process, but only exported if
/// OTEL_EXPORTER_OTLP_ENDPOINT is set (e.g. http://otel-collector:4317), so a default setup sends nothing anywhere.
/// The standard OTEL_* environment variables (protocol, headers, service name, …) are honored.
/// </summary>
public static class Telemetry
{
    public const string ServiceName = "WissididomApi";

    private static readonly Meter Meter = new(ServiceName, Assembly.GetExecutingAssembly().GetName().Version?.ToString());

    /// <summary>Requests to Twitch or a third-party service that failed, tagged with the service.</summary>
    public static readonly Counter<long> UpstreamFailures = Meter.CreateCounter<long>(
        "wissididomapi.upstream.failures", description: "Failed requests to Twitch or third-party services");

    /// <summary>Calls to the legacy /legacy/chat/settings endpoint, to see whether it is still in use.</summary>
    public static readonly Counter<long> LegacyRequests = Meter.CreateCounter<long>(
        "wissididomapi.legacy.requests", description: "Requests to the legacy chat settings endpoint");

    public static void AddTelemetry(this WebApplicationBuilder builder)
    {
        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName,
                serviceVersion: Assembly.GetExecutingAssembly().GetName().Version?.ToString()))
            .WithTracing(tracing => tracing
                // Health checks run every few seconds and would only add noise
                .AddAspNetCoreInstrumentation(options => options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(ServiceName))
            .WithLogging();

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            otel.UseOtlpExporter();
    }
}
