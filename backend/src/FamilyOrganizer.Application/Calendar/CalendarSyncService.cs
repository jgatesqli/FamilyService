using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Households;
using FamilyOrganizer.Domain.Calendar;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Application.Calendar;

/// <summary>
/// Imports events from external calendars (read-only). Used by the background sync job and "Sync now".
/// Failures are recorded on the account/calendar and existing events are kept, so the app keeps working offline.
/// </summary>
[Service]
public class CalendarSyncService(
    IAppDbContext db,
    ICalDavClient calDav,
    IIcsFeedClient icsFeeds,
    ISecretProtector secrets,
    HouseholdCache household,
    IHouseholdClock clock,
    IChangeNotifier notifier,
    ILogger<CalendarSyncService> logger)
{
    public static readonly TimeSpan PastWindow = TimeSpan.FromDays(60);
    public static readonly TimeSpan FutureWindow = TimeSpan.FromDays(365);

    /// <summary>Syncs every enabled calendar of the account. Returns true when everything succeeded.</summary>
    public async Task<bool> SyncAccountAsync(Guid accountId, CancellationToken ct)
    {
        var account = await db.Set<ExternalCalendarAccount>().Include(a => a.Calendars).FirstOrDefaultAsync(a => a.Id == accountId, ct)
            ?? throw new NotFoundException("Calendar account not found.");

        var zone = household.Current?.TimeZone ?? "UTC";
        var password = account.EncryptedSecret is null ? null : TryUnprotect(account.EncryptedSecret);
        var changed = false;
        string? accountError = null;

        foreach (var calendar in account.Calendars)
        {
            if (!calendar.Enabled)
            {
                changed |= await RemoveEventsAsync(calendar.Id, ct);
                continue;
            }

            try
            {
                var documents = await FetchAsync(account, calendar, password, ct);
                var parsed = IcsParser.Parse(documents, zone);
                changed |= await UpsertAsync(calendar, parsed, ct);
                calendar.LastError = null;
            }
            catch (CalendarSyncException ex)
            {
                calendar.LastError = ex.Message;
                accountError ??= ex.Message;
                logger.LogWarning("Calendar sync failed for {Calendar}: {Message}", calendar.DisplayName, ex.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                calendar.LastError = "Sync failed unexpectedly.";
                accountError ??= calendar.LastError;
                logger.LogError(ex, "Calendar sync failed for {Calendar}", calendar.DisplayName);
            }
            calendar.LastSyncAtUtc = DateTime.UtcNow;
        }

        account.LastSyncAtUtc = DateTime.UtcNow;
        account.LastError = accountError;
        if (accountError is null) account.LastSuccessAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        if (changed) await notifier.NotifyAsync(ChangeTopics.Calendar);
        return accountError is null;
    }

    public async Task<bool> RemoveEventsAsync(Guid calendarId, CancellationToken ct)
    {
        var events = await db.Set<CalendarEvent>().Where(e => e.ExternalCalendarId == calendarId).ToListAsync(ct);
        if (events.Count == 0) return false;
        db.Set<CalendarEvent>().RemoveRange(events);
        return true;
    }

    private async Task<IReadOnlyList<string>> FetchAsync(ExternalCalendarAccount account, ExternalCalendar calendar, string? password, CancellationToken ct)
    {
        if (account.Type == ExternalAccountType.IcsUrl)
            return [await icsFeeds.FetchAsync(calendar.RemoteUrl, ct)];

        if (string.IsNullOrEmpty(account.Username) || string.IsNullOrEmpty(password))
            throw new CalendarSyncException("The account's username or password is missing. Edit the account to re-enter them.", true);

        var now = DateTime.UtcNow;
        return await calDav.FetchEventsAsync(calendar.RemoteUrl, account.Username, password, now - PastWindow, now + FutureWindow, ct);
    }

    private async Task<bool> UpsertAsync(ExternalCalendar calendar, IReadOnlyList<ParsedExternalEvent> parsed, CancellationToken ct)
    {
        var existing = await db.Set<CalendarEvent>().Include(e => e.Members)
            .Where(e => e.ExternalCalendarId == calendar.Id)
            .ToListAsync(ct);

        var byKey = new Dictionary<(string?, string?), CalendarEvent>();
        var changed = false;
        foreach (var e in existing)
        {
            if (!byKey.TryAdd((e.ExternalUid, e.ExternalRecurrenceId), e))
            {
                db.Set<CalendarEvent>().Remove(e); // duplicate from an earlier sync
                changed = true;
            }
        }

        var seen = new HashSet<(string?, string?)>();
        foreach (var p in parsed)
        {
            var key = ((string?)p.Uid, p.RecurrenceIdKey);
            if (!seen.Add(key)) continue;

            if (!byKey.TryGetValue(key, out var e))
            {
                e = new CalendarEvent { ExternalCalendarId = calendar.Id, ExternalUid = p.Uid, ExternalRecurrenceId = p.RecurrenceIdKey };
                db.Set<CalendarEvent>().Add(e);
                changed = true;
            }

            changed |= Apply(e, p, calendar.OwnerUserId);
        }

        // Remove events that disappeared upstream. Old one-off events outside the fetched window are kept as history.
        var windowStart = clock.Now - PastWindow;
        foreach (var (key, e) in byKey)
        {
            if (seen.Contains(key)) continue;
            if (e.RecurrenceRule is not null || e.End >= windowStart)
            {
                db.Set<CalendarEvent>().Remove(e);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Copies parsed values onto the entity; returns true if anything changed.</summary>
    public static bool Apply(CalendarEvent e, ParsedExternalEvent p, Guid? ownerUserId)
    {
        var changed = e.Title != p.Title || e.Description != p.Description || e.Location != p.Location
            || e.Start != p.Start || e.End != p.End || e.IsAllDay != p.IsAllDay || e.RecurrenceRule != p.RecurrenceRule
            || e.OriginalStart != p.OriginalStart || !e.ExceptionDates.SequenceEqual(p.ExceptionDates);

        if (changed)
        {
            e.Title = p.Title;
            e.Description = p.Description;
            e.Location = p.Location;
            e.Start = p.Start;
            e.End = p.End;
            e.IsAllDay = p.IsAllDay;
            e.RecurrenceRule = p.RecurrenceRule;
            e.OriginalStart = p.OriginalStart;
            e.ExceptionDates = [.. p.ExceptionDates];
            e.UpdatedAtUtc = DateTime.UtcNow;
        }

        changed |= SetOwner(e, ownerUserId);
        return changed;
    }

    public static bool SetOwner(CalendarEvent e, Guid? ownerUserId)
    {
        var current = e.Members.Select(m => m.UserId).ToList();
        var wanted = ownerUserId is { } id ? new List<Guid> { id } : [];
        if (current.Count == wanted.Count && current.All(wanted.Contains)) return false;
        e.Members.Clear();
        foreach (var userId in wanted) e.Members.Add(new CalendarEventMember { EventId = e.Id, UserId = userId });
        return true;
    }

    private string? TryUnprotect(string encrypted)
    {
        try
        {
            return secrets.Unprotect(encrypted);
        }
        catch (Exception ex)
        {
            // Happens if the data protection keys were lost (e.g. the /data volume was recreated).
            logger.LogWarning(ex, "Could not decrypt calendar credentials");
            return null;
        }
    }
}
