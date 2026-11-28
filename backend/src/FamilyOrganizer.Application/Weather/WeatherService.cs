using System.Text.Json;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Households;
using FamilyOrganizer.Domain.Households;
using FamilyOrganizer.Domain.Weather;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Weather;

[Service]
public class WeatherService(IAppDbContext db, HouseholdCache household, IWeatherProvider provider, IChangeNotifier notifier, IHouseholdClock clock)
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(2);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<WeatherDto> GetAsync(CancellationToken ct)
    {
        var h = household.Current;
        var unit = h?.TemperatureUnit == TemperatureUnit.Celsius ? "C" : "F";
        if (h?.Latitude is null || h.Longitude is null)
            return new WeatherDto(WeatherStatus.NotConfigured, null, unit, null, null, [], []);

        var snapshot = await db.Set<WeatherSnapshot>().AsNoTracking().OrderByDescending(s => s.FetchedAtUtc).FirstOrDefaultAsync(ct);
        var forecast = Deserialize(snapshot);
        if (snapshot is null || forecast is null || !Matches(snapshot, h))
            return new WeatherDto(WeatherStatus.Unavailable, snapshot?.FetchedAtUtc, unit, h.LocationName, null, [], []);

        var stale = DateTime.UtcNow - snapshot.FetchedAtUtc > StaleAfter;
        // Only show forecast hours from the current hour on.
        var hourStart = clock.Now.Date.AddHours(clock.Now.Hour);
        var today = clock.Today;
        return new WeatherDto(
            stale ? WeatherStatus.Stale : WeatherStatus.Ok,
            snapshot.FetchedAtUtc,
            forecast.Unit,
            h.LocationName,
            forecast.Current,
            forecast.Hourly.Where(x => x.Time >= hourStart).Take(36).ToList(),
            forecast.Daily.Where(d => d.Date >= today).ToList());
    }

    /// <summary>True when the stored forecast is missing, old, or for a different location/unit.</summary>
    public async Task<bool> NeedsRefreshAsync(CancellationToken ct)
    {
        var h = household.Current;
        if (h?.Latitude is null || h.Longitude is null) return false;
        var snapshot = await db.Set<WeatherSnapshot>().AsNoTracking().OrderByDescending(s => s.FetchedAtUtc).FirstOrDefaultAsync(ct);
        return snapshot is null || !Matches(snapshot, h) || DateTime.UtcNow - snapshot.FetchedAtUtc >= RefreshInterval;
    }

    /// <summary>Fetches a new forecast and stores it. Throws on network/service errors.</summary>
    public async Task RefreshAsync(CancellationToken ct)
    {
        var h = household.Current;
        if (h?.Latitude is null || h.Longitude is null) return;

        var forecast = await provider.FetchAsync(h.Latitude.Value, h.Longitude.Value, h.TemperatureUnit == TemperatureUnit.Fahrenheit, h.TimeZone, ct);

        var all = await db.Set<WeatherSnapshot>().ToListAsync(ct);
        var snapshot = all.FirstOrDefault();
        if (snapshot is null)
        {
            snapshot = new WeatherSnapshot();
            db.Set<WeatherSnapshot>().Add(snapshot);
        }
        foreach (var extra in all.Skip(1)) db.Set<WeatherSnapshot>().Remove(extra);

        snapshot.FetchedAtUtc = DateTime.UtcNow;
        snapshot.Latitude = h.Latitude.Value;
        snapshot.Longitude = h.Longitude.Value;
        snapshot.ForecastJson = JsonSerializer.Serialize(forecast, Json);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Weather);
    }

    private static bool Matches(WeatherSnapshot s, Household h)
    {
        var forecast = Deserialize(s);
        var unit = h.TemperatureUnit == TemperatureUnit.Celsius ? "C" : "F";
        return forecast?.Unit == unit
            && Math.Abs(s.Latitude - h.Latitude!.Value) < 0.001
            && Math.Abs(s.Longitude - h.Longitude!.Value) < 0.001;
    }

    private static WeatherForecast? Deserialize(WeatherSnapshot? s)
    {
        if (s is null || string.IsNullOrEmpty(s.ForecastJson)) return null;
        try
        {
            return JsonSerializer.Deserialize<WeatherForecast>(s.ForecastJson, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
