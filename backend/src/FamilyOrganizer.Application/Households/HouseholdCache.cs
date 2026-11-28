using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Application.Households;

/// <summary>
/// Caches the single household settings row; settings are read on nearly every request.
/// Call <see cref="Invalidate"/> after changing the household.
/// </summary>
[Service(ServiceLifetime.Singleton)]
public class HouseholdCache(IServiceScopeFactory scopeFactory)
{
    private Household? _cached;

    public Household? Current
    {
        get
        {
            if (_cached is not null) return _cached;
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            _cached = db.Set<Household>().AsNoTracking().FirstOrDefault();
            return _cached;
        }
    }

    public void Invalidate() => _cached = null;
}

[Service]
public class HouseholdClock(HouseholdCache cache) : IHouseholdClock
{
    private TimeZoneInfo? _zone;

    public TimeZoneInfo Zone => _zone ??= ResolveZone(cache.Current?.TimeZone);
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime Now => ToLocal(DateTime.UtcNow);
    public DateOnly Today => DateOnly.FromDateTime(Now);

    public DateTime ToLocal(DateTime utc) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone), DateTimeKind.Unspecified);

    public DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    public static TimeZoneInfo ResolveZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : TimeZoneInfo.Utc;
    }
}
