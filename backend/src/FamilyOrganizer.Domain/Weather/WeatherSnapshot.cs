using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Weather;

/// <summary>
/// The most recent forecast, stored so the app can show it while offline. There is at most one row.
/// </summary>
public class WeatherSnapshot : Entity
{
    public DateTime FetchedAtUtc { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>Normalized forecast JSON (see the Application weather DTOs).</summary>
    public string ForecastJson { get; set; } = "";
}
