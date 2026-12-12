using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WissididomApi.Logic;

namespace WissididomApi.Tests.Infrastructure;

/// <summary>
/// Hosts the API in memory, with Twitch replaced by <see cref="FakeTwitchHandler"/>
/// and the clock fixed to <see cref="Now"/>.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Saturday, 2026-12-12 23:30 UTC (already Sunday in Europe/Berlin).</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 23, 30, 0, TimeSpan.Zero);

    public FakeTwitchHandler Twitch { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TwitchApi>();
            services.AddScoped(_ => new TwitchApi("test-client-id", "test-client-secret", handler: Twitch));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        });
    }
}

public class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
