using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WissididomApi.Logic;

namespace WissididomApi.Tests.Infrastructure;

/// <summary>
/// Hosts the API in memory. Twitch is replaced by <see cref="FakeTwitchHandler"/>, Open-Meteo and
/// Frankfurter by <see cref="FakeExternalHandler"/>, the clock starts at <see cref="Now"/> and
/// rate limiting is off (see <see cref="RateLimitingTests"/>).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Saturday, 2026-12-12 23:30 UTC (already Sunday in Europe/Berlin).</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 23, 30, 0, TimeSpan.Zero);

    public FakeTwitchHandler Twitch { get; } = new();
    public FakeExternalHandler External { get; } = new();
    public FakeClock Clock { get; } = new(Now);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("RateLimiting:PermitLimit", "0");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TwitchApi>();
            services.AddSingleton(sp => new TwitchApi("test-client-id", "test-client-secret", handler: Twitch,
                cache: sp.GetRequiredService<IMemoryCache>()));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddHttpClient(WeatherService.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => External);
            services.AddHttpClient(CurrencyService.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => External);
        });
    }
}

public class FakeClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => UtcNow;
}
