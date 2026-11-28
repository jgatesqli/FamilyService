namespace FamilyOrganizer.Application.Weather;

public record CurrentWeatherDto(
    double Temperature,
    double ApparentTemperature,
    int WeatherCode,
    bool IsDay,
    double WindSpeed,
    double Precipitation,
    string Description);

/// <summary>Hourly time is household wall-clock time ("2026-11-28T14:00:00").</summary>
public record HourlyWeatherDto(DateTime Time, double Temperature, int WeatherCode, int? PrecipitationProbability, bool IsDay);

public record DailyWeatherDto(
    DateOnly Date,
    double High,
    double Low,
    int WeatherCode,
    int? PrecipitationProbability,
    double? PrecipitationSum,
    string Description);

/// <summary>Normalized forecast as stored in WeatherSnapshot.ForecastJson.</summary>
public record WeatherForecast(
    string Unit,
    CurrentWeatherDto? Current,
    IReadOnlyList<HourlyWeatherDto> Hourly,
    IReadOnlyList<DailyWeatherDto> Daily);

public static class WeatherStatus
{
    public const string Ok = "ok";
    public const string Stale = "stale";
    public const string Unavailable = "unavailable";
    public const string NotConfigured = "not-configured";
}

public record WeatherDto(
    string Status,
    DateTime? FetchedAtUtc,
    string Unit,
    string? LocationName,
    CurrentWeatherDto? Current,
    IReadOnlyList<HourlyWeatherDto> Hourly,
    IReadOnlyList<DailyWeatherDto> Daily);

/// <summary>Fetches a forecast from a weather service (Open-Meteo, implemented in Infrastructure).</summary>
public interface IWeatherProvider
{
    /// <param name="fahrenheit">Use °F / mph / inches when true, otherwise °C / km/h / mm.</param>
    /// <param name="timeZone">IANA time zone that hourly/daily times are returned in.</param>
    Task<WeatherForecast> FetchAsync(double latitude, double longitude, bool fahrenheit, string timeZone, CancellationToken ct);
}
