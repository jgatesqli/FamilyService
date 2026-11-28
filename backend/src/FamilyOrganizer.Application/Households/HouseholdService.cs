using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Users;
using FamilyOrganizer.Domain.Households;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Households;

public record HouseholdDto(
    string Name,
    string TimeZone,
    string? LocationName,
    double? Latitude,
    double? Longitude,
    TemperatureUnit TemperatureUnit,
    int WeekStartsOn,
    string MealColor,
    string FamilyColor,
    int ScreensaverMinutes,
    int ScreensaverSlideSeconds,
    int DisplaySessionMinutes,
    int CalendarSyncMinutes,
    bool NightModeEnabled,
    TimeOnly NightModeStart,
    TimeOnly NightModeEnd)
{
    public static HouseholdDto From(Household h) => new(
        h.Name, h.TimeZone, h.LocationName, h.Latitude, h.Longitude, h.TemperatureUnit, h.WeekStartsOn,
        h.MealColor, h.FamilyColor, h.ScreensaverMinutes, h.ScreensaverSlideSeconds, h.DisplaySessionMinutes,
        h.CalendarSyncMinutes, h.NightModeEnabled, h.NightModeStart, h.NightModeEnd);
}

[Service]
public class HouseholdService(
    IAppDbContext db,
    ICurrentUser currentUser,
    HouseholdCache cache,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    public HouseholdDto? Get() => cache.Current is { } h ? HouseholdDto.From(h) : null;

    public async Task<HouseholdDto> UpdateAsync(HouseholdDto request, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var household = await db.Set<Household>().FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Household is not set up.");
        Apply(household, request);
        await audit.RecordAsync("household.updated", "Household", household.Id, "Updated household settings", ct);
        await db.SaveChangesAsync(ct);
        cache.Invalidate();
        await notifier.NotifyAsync(ChangeTopics.Household, ChangeTopics.Weather);
        return HouseholdDto.From(household);
    }

    /// <summary>Validates and copies settings onto the entity; shared with the setup wizard.</summary>
    public static void Apply(Household household, HouseholdDto request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 80) throw new ValidationException("Household name is required (max 80 characters).");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZone ?? "", out _)) throw new ValidationException("Unknown time zone.");
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180) throw new ValidationException("Invalid location.");
        if (request.WeekStartsOn is not (0 or 1)) throw new ValidationException("Week must start on Sunday or Monday.");

        household.Name = name;
        household.TimeZone = request.TimeZone!;
        household.LocationName = string.IsNullOrWhiteSpace(request.LocationName) ? null : request.LocationName.Trim();
        household.Latitude = request.Latitude;
        household.Longitude = request.Longitude;
        household.TemperatureUnit = request.TemperatureUnit;
        household.WeekStartsOn = request.WeekStartsOn;
        household.MealColor = UserService.ValidateColor(request.MealColor);
        household.FamilyColor = UserService.ValidateColor(request.FamilyColor);
        household.ScreensaverMinutes = Math.Clamp(request.ScreensaverMinutes, 0, 240);
        household.ScreensaverSlideSeconds = Math.Clamp(request.ScreensaverSlideSeconds, 3, 300);
        household.DisplaySessionMinutes = Math.Clamp(request.DisplaySessionMinutes, 1, 60);
        household.CalendarSyncMinutes = Math.Clamp(request.CalendarSyncMinutes, 5, 1440);
        household.NightModeEnabled = request.NightModeEnabled;
        household.NightModeStart = request.NightModeStart;
        household.NightModeEnd = request.NightModeEnd;
    }
}
