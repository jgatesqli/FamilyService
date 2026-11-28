using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Households;

/// <summary>
/// Household-wide settings. There is exactly one row, created by the setup wizard.
/// </summary>
public class Household : Entity
{
    public string Name { get; set; } = "";

    /// <summary>IANA time zone id, e.g. "America/Denver". Event and chore times are wall-clock times in this zone.</summary>
    public string TimeZone { get; set; } = "UTC";

    public string? LocationName { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public TemperatureUnit TemperatureUnit { get; set; } = TemperatureUnit.Fahrenheit;

    /// <summary>0 = Sunday, 1 = Monday.</summary>
    public int WeekStartsOn { get; set; }

    public string MealColor { get; set; } = "#f59f00";
    public string FamilyColor { get; set; } = "#6c757d";

    public int ScreensaverMinutes { get; set; } = 5;
    public int ScreensaverSlideSeconds { get; set; } = 10;
    public int DisplaySessionMinutes { get; set; } = 2;
    public int CalendarSyncMinutes { get; set; } = 15;

    public bool NightModeEnabled { get; set; }
    public TimeOnly NightModeStart { get; set; } = new(22, 0);
    public TimeOnly NightModeEnd { get; set; } = new(6, 0);

    public DateTime? SetupCompletedAtUtc { get; set; }
}

public enum TemperatureUnit
{
    Fahrenheit,
    Celsius,
}
