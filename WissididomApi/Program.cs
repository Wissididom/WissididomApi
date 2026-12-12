using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using WissididomApi.Logic;

namespace WissididomApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddControllers();
            builder.Services.AddSingleton(TimeProvider.System);
            // Bounded, so a flood of distinct lookups can't grow memory without limit (every entry has Size = 1)
            builder.Services.AddMemoryCache(options => options.SizeLimit = 10_000);
            builder.Services.AddScoped<IVersionsInfo, VersionsInfo>();
            builder.Services.AddSingleton<TwitchApi>(sp => new TwitchApi(
                Environment.GetEnvironmentVariable("TWITCH_CLIENT_ID") ?? "",
                Environment.GetEnvironmentVariable("TWITCH_CLIENT_SECRET") ?? "",
                cache: sp.GetRequiredService<IMemoryCache>()));

            var userAgent = $"WissididomApi/{Assembly.GetExecutingAssembly().GetName().Version}";
            foreach (var name in new[] { WeatherService.HttpClientName, CurrencyService.HttpClientName })
            {
                builder.Services.AddHttpClient(name, client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(5);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
                });
            }
            builder.Services.AddSingleton<WeatherService>();
            builder.Services.AddSingleton<CurrencyService>();

            builder.Services.Configure<RateLimitSettings>(builder.Configuration.GetSection("RateLimiting"));
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = (context, cancellationToken) =>
                {
                    context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                    return new ValueTask(context.HttpContext.Response.WriteAsync(
                        "Too many requests. Please slow down.", cancellationToken));
                };
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var settings = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitSettings>>().CurrentValue;
                    if (settings.PermitLimit <= 0)
                        return RateLimitPartition.GetNoLimiter("disabled");
                    var client = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PermitLimit,
                        Window = TimeSpan.FromSeconds(Math.Max(1, settings.WindowSeconds)),
                        QueueLimit = 0,
                    });
                });
            });

            var app = builder.Build();

            // Use the client IP from X-Forwarded-For, but only when the request comes from a trusted proxy
            // (by default only loopback, i.e. a reverse proxy on the same machine), so clients can't spoof it.
            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            });

            // Answer errors with a short plain-text message and never leak exception details to clients
            app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
            {
                var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                var (status, message) = error switch
                {
                    UpstreamUnavailableException e => (StatusCodes.Status503ServiceUnavailable,
                        $"{e.Service} is currently unavailable. Please try again later."),
                    TwitchApiException e => (e.StatusCode, $"Twitch Error: {e.Message}"),
                    _ => (StatusCodes.Status500InternalServerError, "Internal server error."),
                };
                context.Response.StatusCode = status;
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync(message);
            }));

            app.UseRateLimiter();
            app.MapControllers();
            app.Run();
        }
    }
}
