using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Calendar;

/// <summary>
/// A calendar event. Start/End are wall-clock times in the household time zone.
/// For all-day events End is exclusive (midnight after the last day).
/// </summary>
public class CalendarEvent : Entity
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? Location { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public bool IsAllDay { get; set; }

    /// <summary>iCalendar RRULE value without the "RRULE:" prefix, e.g. "FREQ=WEEKLY;BYDAY=MO,WE".</summary>
    public string? RecurrenceRule { get; set; }

    /// <summary>Occurrence start times removed from the series (EXDATE).</summary>
    public List<DateTime> ExceptionDates { get; set; } = [];

    /// <summary>Set on a detached occurrence that overrides one occurrence of a series.</summary>
    public Guid? RecurrenceParentId { get; set; }
    public DateTime? OriginalStart { get; set; }

    /// <summary>Set for events imported from an external calendar (read-only in the app).</summary>
    public Guid? ExternalCalendarId { get; set; }
    public ExternalCalendar? ExternalCalendar { get; set; }
    public string? ExternalUid { get; set; }

    /// <summary>RECURRENCE-ID of an imported override, as received.</summary>
    public string? ExternalRecurrenceId { get; set; }

    public List<CalendarEventMember> Members { get; set; } = [];

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CalendarEventMember
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }
}
