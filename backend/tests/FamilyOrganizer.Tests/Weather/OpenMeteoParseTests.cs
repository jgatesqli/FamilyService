using FamilyOrganizer.Infrastructure.Weather;

namespace FamilyOrganizer.Tests.Weather;

public class OpenMeteoParseTests
{
    private const string Sample = """
        {
          "latitude": 39.74, "longitude": -104.98, "timezone": "America/Denver",
          "current": { "time": "2026-11-28T12:15", "temperature_2m": 41.36, "apparent_temperature": 35.1, "weather_code": 3,
                       "is_day": 1, "wind_speed_10m": 8.2, "precipitation": 0.0 },
          "hourly": {
            "time": ["2026-11-28T12:00", "2026-11-28T13:00", "2026-11-28T14:00"],
            "temperature_2m": [41.0, 43.2, null],
            "weather_code": [3, 61, 61],
            "precipitation_probability": [10, 55, 60],
            "is_day": [1, 1, 1]
          },
          "daily": {
            "time": ["2026-11-28", "2026-11-29"],
            "weather_code": [61, 73],
            "temperature_2m_max": [45.1, 33.0],
            "temperature_2m_min": [28.4, 20.6],
            "precipitation_probability_max": [60, 80],
            "precipitation_sum": [0.12, 0.4]
          }
        }
        """;

    [Fact]
    public void Parses_current_hourly_and_daily()
    {
        var f = OpenMeteoWeatherProvider.Parse(Sample, fahrenheit: true);

        Assert.Equal("F", f.Unit);
        Assert.NotNull(f.Current);
        Assert.Equal(41.4, f.Current!.Temperature);
        Assert.Equal("Overcast", f.Current.Description);
        Assert.True(f.Current.IsDay);

        Assert.Equal(2, f.Hourly.Count); // the null temperature is skipped
        Assert.Equal(new DateTime(2026, 11, 28, 13, 0, 0), f.Hourly[1].Time);
        Assert.Equal(55, f.Hourly[1].PrecipitationProbability);

        Assert.Equal(2, f.Daily.Count);
        Assert.Equal(new DateOnly(2026, 11, 29), f.Daily[1].Date);
        Assert.Equal(33.0, f.Daily[1].High);
        Assert.Equal("Snow", f.Daily[1].Description);
        Assert.Equal(80, f.Daily[1].PrecipitationProbability);
    }

    [Fact]
    public void Url_includes_units_and_timezone()
    {
        var url = OpenMeteoWeatherProvider.BuildUrl(39.7392, -104.9903, true, "America/Denver");
        Assert.Contains("latitude=39.7392", url);
        Assert.Contains("longitude=-104.9903", url);
        Assert.Contains("temperature_unit=fahrenheit", url);
        Assert.Contains("timezone=America%2FDenver", url);
        Assert.DoesNotContain("fahrenheit", OpenMeteoWeatherProvider.BuildUrl(1, 2, false, "UTC"));
    }

    [Fact]
    public void Handles_missing_sections()
    {
        var f = OpenMeteoWeatherProvider.Parse("{}", fahrenheit: false);
        Assert.Equal("C", f.Unit);
        Assert.Null(f.Current);
        Assert.Empty(f.Hourly);
        Assert.Empty(f.Daily);
    }
}
