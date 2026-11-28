using FamilyOrganizer.Domain.Calendar;

namespace FamilyOrganizer.Application.Calendar;

/// <summary>One occurrence of an event within a requested range. Times are household wall-clock time.</summary>
public record CalendarOccurrenceDto(
    string Id,
    Guid EventId,
    DateTime OccurrenceStart,
    DateTime Start,
    DateTime End,
    bool IsAllDay,
    string Title,
    string? Description,
    string? Location,
    IReadOnlyList<Guid> MemberIds,
    bool IsRecurring,
    string? RecurrenceRule,
    bool IsExternal,
    string? SourceName,
    string? SourceColor);

/// <summary>Full event details for the editor.</summary>
public record CalendarEventDto(
    Guid Id,
    string Title,
    string? Description,
    string? Location,
    DateTime Start,
    DateTime End,
    bool IsAllDay,
    string? RecurrenceRule,
    IReadOnlyList<DateTime> ExceptionDates,
    Guid? RecurrenceParentId,
    DateTime? OriginalStart,
    IReadOnlyList<Guid> MemberIds,
    bool IsExternal,
    string? SourceName)
{
    public static CalendarEventDto From(CalendarEvent e) => new(
        e.Id, e.Title, e.Description, e.Location, e.Start, e.End, e.IsAllDay, e.RecurrenceRule, e.ExceptionDates,
        e.RecurrenceParentId, e.OriginalStart, e.Members.Select(m => m.UserId).ToList(),
        e.ExternalCalendarId is not null, e.ExternalCalendar?.DisplayName);
}

public record SaveEventRequest(
    string Title,
    string? Description,
    string? Location,
    DateTime Start,
    DateTime End,
    bool IsAllDay,
    IReadOnlyList<Guid>? MemberIds,
    string? RecurrenceRule);

public enum EditScope
{
    /// <summary>The whole series (or the single event when it doesn't repeat).</summary>
    Series,

    /// <summary>Only the occurrence starting at the given time.</summary>
    Occurrence,
}
