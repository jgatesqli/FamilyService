using System.Globalization;
using System.Text.Json;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Weather;

namespace FamilyOrganizer.Infrastructure.Weather;

/// <summary>Forecasts from Open-Meteo (free, no API key): https://open-meteo.com/en/docs</summary>
[Service]
public class OpenMeteoWeatherProvider(IHttpClientFactory httpClientFactory) : IWeatherProvider
{
    public async Task<WeatherForecast> FetchAsync(double latitude, double longitude, bool fahrenheit, string timeZone, CancellationToken ct)
    {
        var url = BuildUrl(latitude, longitude, fahrenheit, timeZone);
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);
        try
        {
            var json = await client.GetStringAsync(url, ct);
            return Parse(json, fahrenheit);
        }
        catch (HttpRequestException ex)
        {
            throw new AppException(503, $"Weather service unavailable: {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AppException(503, "Weather service timed out.");
        }
    }

    public static string BuildUrl(double latitude, double longitude, bool fahrenheit, string timeZone)
    {
        var inv = CultureInfo.InvariantCulture;
        var units = fahrenheit ? "&temperature_unit=fahrenheit&wind_speed_unit=mph&precipitation_unit=inch" : "";
        return "https://api.open-meteo.com/v1/forecast"
            + $"?latitude={latitude.ToString("0.####", inv)}&longitude={longitude.ToString("0.####", inv)}"
            + "&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_speed_10m,precipitation"
            + "&hourly=temperature_2m,weather_code,precipitation_probability,is_day"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,precipitation_sum"
            + "&forecast_days=16&past_hours=1&forecast_hours=48"
            + $"&timezone={Uri.EscapeDataString(string.IsNullOrWhiteSpace(timeZone) ? "auto" : timeZone)}"
            + units;
    }

    /// <summary>Converts the Open-Meteo response to the app's normalized forecast.</summary>
    public static WeatherForecast Parse(string json, bool fahrenheit)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        CurrentWeatherDto? current = null;
        if (root.TryGetProperty("current", out var c))
        {
            var code = Int(c, "weather_code") ?? 0;
            current = new CurrentWeatherDto(
                Round(Num(c, "temperature_2m")),
                Round(Num(c, "apparent_temperature")),
                code,
                (Int(c, "is_day") ?? 1) == 1,
                Round(Num(c, "wind_speed_10m")),
                Num(c, "precipitation") ?? 0,
                WeatherCodes.Describe(code));
        }

        var hourly = new List<HourlyWeatherDto>();
        if (root.TryGetProperty("hourly", out var h) && h.TryGetProperty("time", out var hTimes))
        {
            for (var i = 0; i < hTimes.GetArrayLength(); i++)
            {
                if (!DateTime.TryParse(hTimes[i].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) continue;
                var temp = Num(h, "temperature_2m", i);
                if (temp is null) continue;
                hourly.Add(new HourlyWeatherDto(
                    DateTime.SpecifyKind(time, DateTimeKind.Unspecified),
                    Round(temp),
                    Int(h, "weather_code", i) ?? 0,
                    Int(h, "precipitation_probability", i),
                    (Int(h, "is_day", i) ?? 1) == 1));
            }
        }

        var daily = new List<DailyWeatherDto>();
        if (root.TryGetProperty("daily", out var d) && d.TryGetProperty("time", out var dTimes))
        {
            for (var i = 0; i < dTimes.GetArrayLength(); i++)
            {
                if (!DateOnly.TryParse(dTimes[i].GetString(), CultureInfo.InvariantCulture, out var date)) continue;
                var high = Num(d, "temperature_2m_max", i);
                var low = Num(d, "temperature_2m_min", i);
                if (high is null || low is null) continue;
                var code = Int(d, "weather_code", i) ?? 0;
                daily.Add(new DailyWeatherDto(date, Round(high), Round(low), code,
                    Int(d, "precipitation_probability_max", i), Num(d, "precipitation_sum", i), WeatherCodes.Describe(code)));
            }
        }

        return new WeatherForecast(fahrenheit ? "F" : "C", current, hourly, daily);
    }

    private static double Round(double? v) => Math.Round(v ?? 0, 1);

    private static double? Num(JsonElement obj, string name, int? index = null)
    {
        if (!obj.TryGetProperty(name, out var v)) return null;
        if (index is { } i)
        {
            if (v.ValueKind != JsonValueKind.Array || i >= v.GetArrayLength()) return null;
            v = v[i];
        }
        return v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    }

    private static int? Int(JsonElement obj, string name, int? index = null) =>
        Num(obj, name, index) is { } n ? (int)Math.Round(n) : null;
}
