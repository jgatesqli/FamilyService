using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Calendar;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Calendar;

[Service]
public class CalendarService(IAppDbContext db, ICurrentUser currentUser, IAuditLog audit, IChangeNotifier notifier)
{
    /// <summary>Largest range a single request may ask for, to keep recurrence expansion cheap.</summary>
    private const int MaxRangeDays = 400;

    public async Task<IReadOnlyList<CalendarOccurrenceDto>> ListOccurrencesAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from) throw new ValidationException("'to' must be on or after 'from'.");
        if (to.DayNumber - from.DayNumber > MaxRangeDays) throw new ValidationException($"Date range is limited to {MaxRangeDays} days.");

        var rangeStart = from.ToDateTime(TimeOnly.MinValue);
        var rangeEnd = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var events = await db.Set<CalendarEvent>().AsNoTracking()
            .Include(e => e.Members)
            .Include(e => e.ExternalCalendar)
            .Where(e => e.ExternalCalendarId == null || e.ExternalCalendar!.Enabled)
            .Where(e => e.RecurrenceRule != null
                ? e.Start < rangeEnd
                : (e.Start < rangeEnd && e.End > rangeStart) || (e.Start >= rangeStart && e.Start < rangeEnd))
            .ToListAsync(ct);

        return CalendarExpander.Expand(events, rangeStart, rangeEnd);
    }

    public async Task<CalendarEventDto> GetAsync(Guid id, CancellationToken ct)
    {
        var e = await db.Set<CalendarEvent>().AsNoTracking()
            .Include(x => x.Members).Include(x => x.ExternalCalendar)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Event not found.");
        return CalendarEventDto.From(e);
    }

    public async Task<CalendarEventDto> CreateAsync(SaveEventRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        var e = new CalendarEvent { CreatedByUserId = user.Id };
        await ApplyAsync(e, request, allowRecurrence: true, ct);
        db.Set<CalendarEvent>().Add(e);
        await audit.RecordAsync("calendar.created", "CalendarEvent", e.Id, $"Added event \"{e.Title}\" on {e.Start:MMM d}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Calendar);
        return CalendarEventDto.From(e);
    }

    public async Task<CalendarEventDto> UpdateAsync(Guid id, EditScope scope, DateTime? occurrenceStart, SaveEventRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        var e = await LoadEditableAsync(id, ct);

        CalendarEvent target;
        if (scope == EditScope.Occurrence && e.RecurrenceRule is not null)
        {
            var original = occurrenceStart ?? throw new ValidationException("occurrenceStart is required to edit a single occurrence.");
            if (!e.ExceptionDates.Contains(original)) e.ExceptionDates = [.. e.ExceptionDates, original];
            target = new CalendarEvent
            {
                RecurrenceParentId = e.Id,
                OriginalStart = original,
                CreatedByUserId = user.Id,
            };
            await ApplyAsync(target, request, allowRecurrence: false, ct);
            db.Set<CalendarEvent>().Add(target);
            await audit.RecordAsync("calendar.occurrence-updated", "CalendarEvent", e.Id, $"Changed \"{target.Title}\" on {original:MMM d}", ct);
        }
        else
        {
            target = e;
            await ApplyAsync(e, request, allowRecurrence: e.RecurrenceParentId is null, ct);
            // Old exceptions no longer line up once the series' time changes or it stops repeating.
            if (e.RecurrenceRule is null) e.ExceptionDates = [];
            await audit.RecordAsync("calendar.updated", "CalendarEvent", e.Id, $"Updated event \"{e.Title}\"", ct);
        }

        e.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Calendar);
        return CalendarEventDto.From(target);
    }

    public async Task DeleteAsync(Guid id, EditScope scope, DateTime? occurrenceStart, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var e = await LoadEditableAsync(id, ct);

        if (scope == EditScope.Occurrence && e.RecurrenceRule is not null)
        {
            var original = occurrenceStart ?? throw new ValidationException("occurrenceStart is required to delete a single occurrence.");
            if (!e.ExceptionDates.Contains(original)) e.ExceptionDates = [.. e.ExceptionDates, original];
            e.UpdatedAtUtc = DateTime.UtcNow;
            await audit.RecordAsync("calendar.occurrence-deleted", "CalendarEvent", e.Id, $"Removed \"{e.Title}\" on {original:MMM d}", ct);
        }
        else
        {
            db.Set<CalendarEvent>().Remove(e);
            await audit.RecordAsync("calendar.deleted", "CalendarEvent", e.Id, $"Deleted event \"{e.Title}\"", ct);
        }

        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Calendar);
    }

    private async Task<CalendarEvent> LoadEditableAsync(Guid id, CancellationToken ct)
    {
        var e = await db.Set<CalendarEvent>().Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Event not found.");
        if (e.ExternalCalendarId is not null)
            throw new ValidationException("This event comes from an external calendar. Change it in that calendar instead.");
        return e;
    }

    private async Task ApplyAsync(CalendarEvent e, SaveEventRequest request, bool allowRecurrence, CancellationToken ct)
    {
        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 200) throw new ValidationException("Title is required (max 200 characters).");
        if (request.Description?.Length > 4000) throw new ValidationException("Description is too long.");
        if (request.Location?.Length > 300) throw new ValidationException("Location is too long.");

        var start = DateTime.SpecifyKind(request.Start, DateTimeKind.Unspecified);
        var end = DateTime.SpecifyKind(request.End, DateTimeKind.Unspecified);
        if (request.IsAllDay)
        {
            start = start.Date;
            end = end.Date;
            if (end <= start) end = start.AddDays(1);
        }
        else if (end < start)
        {
            throw new ValidationException("The event must end after it starts.");
        }

        string? rule = null;
        if (allowRecurrence && !string.IsNullOrWhiteSpace(request.RecurrenceRule))
        {
            rule = Recurrence.Normalize(request.RecurrenceRule);
            if (rule.Length > 500 || !Recurrence.IsValid(rule)) throw new ValidationException("The repeat rule is not valid.");
        }

        var memberIds = (request.MemberIds ?? []).Distinct().ToList();
        if (memberIds.Count > 0)
        {
            var known = await db.Set<User>().CountAsync(u => memberIds.Contains(u.Id) && u.IsActive, ct);
            if (known != memberIds.Count) throw new ValidationException("Unknown family member.");
        }

        // Exceptions are occurrence start times; they no longer match once the series moves.
        if (e.Start != start) e.ExceptionDates = [];

        e.Title = title;
        e.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        e.Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();
        e.Start = start;
        e.End = end;
        e.IsAllDay = request.IsAllDay;
        e.RecurrenceRule = rule;

        e.Members.RemoveAll(m => !memberIds.Contains(m.UserId));
        foreach (var id in memberIds.Where(id => e.Members.All(m => m.UserId != id)))
            e.Members.Add(new CalendarEventMember { EventId = e.Id, UserId = id });
    }
}
