using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace WissididomApi.Tests.Infrastructure;

/// <summary>Stands in for Open-Meteo and Frankfurter. Set <see cref="Down"/> to simulate an outage.</summary>
public class FakeExternalHandler : HttpMessageHandler
{
    public record Place(string Name, string Country, double Latitude, double Longitude);

    public record Weather(double Temperature, double ApparentTemperature, int Humidity, int WeatherCode, double WindSpeed);

    /// <summary>How the services fail while they are down.</summary>
    public enum Outage { None, ServerError, NetworkError, Garbage }

    public volatile Outage Down = Outage.None;

    /// <summary>lower-case search name → place</summary>
    public ConcurrentDictionary<string, Place> Places { get; } = new();

    /// <summary>latitude → current weather, reported in whatever unit was requested</summary>
    public ConcurrentDictionary<double, Weather> WeatherByLatitude { get; } = new();

    public Dictionary<string, decimal> Rates { get; set; } = new() { ["USD"] = 1.25m, ["GBP"] = 0.8m, ["JPY"] = 160m };

    public ConcurrentQueue<Uri> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        Requests.Enqueue(uri);
        switch (Down)
        {
            case Outage.ServerError:
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
            case Outage.NetworkError:
                throw new HttpRequestException("Connection refused");
            case Outage.Garbage:
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    { Content = new StringContent("<html>maintenance</html>", Encoding.UTF8, "text/html") });
        }

        var query = QueryHelpers.ParseQuery(uri.Query);
        object body = uri.Host switch
        {
            "geocoding-api.open-meteo.com" => Places.TryGetValue(query["name"].ToString().ToLowerInvariant(), out var place)
                ? new { results = new[] { new { name = place.Name, country = place.Country, latitude = place.Latitude, longitude = place.Longitude } } }
                : new { generationtime_ms = 0.1 },
            "api.open-meteo.com" => WeatherByLatitude[double.Parse(query["latitude"]!, System.Globalization.CultureInfo.InvariantCulture)] is var w
                ? new
                {
                    current = new
                    {
                        temperature_2m = w.Temperature,
                        apparent_temperature = w.ApparentTemperature,
                        relative_humidity_2m = w.Humidity,
                        weather_code = w.WeatherCode,
                        wind_speed_10m = w.WindSpeed,
                    },
                }
                : null!,
            "api.frankfurter.dev" => new { amount = 1.0, @base = "EUR", date = "2026-12-11", rates = Rates },
            _ => null!,
        };
        if (body is null)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        });
    }
}
