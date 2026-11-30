using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Chores;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Chores;

/// <summary>
/// Creates individual <see cref="Chore"/> instances for recurring chores, <see cref="DaysAhead"/> days ahead.
/// Idempotent: dates that already have an instance (unique SeriesId + DueDate) are skipped.
/// </summary>
[Service]
public class ChoreGenerator(IAppDbContext db, IHouseholdClock clock)
{
    public const int DaysAhead = 14;

    /// <summary>When catching up after downtime, don't create more than a week of missed instances.</summary>
    public const int MaxCatchUpDays = 7;

    /// <summary>The dates a series still needs instances for, given today's date.</summary>
    public static IReadOnlyList<DateOnly> DatesToGenerate(ChoreSeries series, DateOnly today)
    {
        if (!series.IsActive) return [];

        var from = series.GeneratedThrough is { } through ? through.AddDays(1) : series.StartDate;
        if (from < series.StartDate) from = series.StartDate;
        if (series.GeneratedThrough is not null && from < today.AddDays(-MaxCatchUpDays)) from = today.AddDays(-MaxCatchUpDays);

        var to = today.AddDays(DaysAhead);
        if (series.EndDate is { } end && end < to) to = end;
        if (to < from) return [];

        return Recurrence.Dates(series.StartDate, series.RecurrenceRule, from, to).ToList();
    }

    public async Task<int> GenerateAllAsync(CancellationToken ct)
    {
        var series = await db.Set<ChoreSeries>().Where(s => s.IsActive).ToListAsync(ct);
        var created = 0;
        foreach (var s in series) created += await GenerateCoreAsync(s, ct);
        await db.SaveChangesAsync(ct);
        return created;
    }

    /// <summary>Adds instances for one (tracked) series; the caller saves.</summary>
    public Task<int> GenerateAsync(ChoreSeries series, CancellationToken ct) => GenerateCoreAsync(series, ct);

    private async Task<int> GenerateCoreAsync(ChoreSeries series, CancellationToken ct)
    {
        var today = clock.Today;
        var dates = DatesToGenerate(series, today);
        var horizon = today.AddDays(DaysAhead);
        series.GeneratedThrough = series.EndDate is { } end && end < horizon ? end : horizon;
        if (dates.Count == 0) return 0;

        // Tracked query: instances removed earlier in this unit of work (series edit) come back from the
        // database but are no longer in Local, so they don't count as existing.
        var local = db.Set<Chore>().Local;
        DateOnly? first = dates[0], last = dates[^1];
        var stored = await db.Set<Chore>()
            .Where(c => c.SeriesId == series.Id && c.DueDate >= first && c.DueDate <= last)
            .ToListAsync(ct);
        var existing = stored.Where(local.Contains).Select(c => c.DueDate).ToHashSet();
        // Also consider instances added to the context but not saved yet.
        foreach (var added in local.Where(c => c.SeriesId == series.Id)) existing.Add(added.DueDate);

        var created = 0;
        foreach (var date in dates.Where(d => !existing.Contains(d)))
        {
            var chore = new Chore
            {
                SeriesId = series.Id,
                Title = series.Title,
                Description = series.Description,
                AssigneeUserId = series.AssigneeUserId,
                AssignedByUserId = series.AssignedByUserId,
                DueDate = date,
                DueTime = series.DueTime,
                Coins = series.Coins,
            };
            chore.Activity.Add(new ChoreActivity { ChoreId = chore.Id, Action = ChoreAction.Created, ActorUserId = series.AssignedByUserId, Note = "Repeating chore" });
            db.Set<Chore>().Add(chore);
            created++;
        }
        return created;
    }
}
