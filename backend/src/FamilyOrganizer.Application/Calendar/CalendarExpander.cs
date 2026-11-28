using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Calendar;

namespace FamilyOrganizer.Application.Calendar;

/// <summary>Turns stored events (single, recurring, detached overrides) into occurrences for a date range.</summary>
public static class CalendarExpander
{
    public static string OccurrenceId(Guid eventId, DateTime occurrenceStart) => $"{eventId}:{occurrenceStart:yyyyMMdd'T'HHmmss}";

    public static IReadOnlyList<CalendarOccurrenceDto> Expand(IEnumerable<CalendarEvent> events, DateTime rangeStart, DateTime rangeEnd)
    {
        var result = new List<CalendarOccurrenceDto>();
        foreach (var e in events)
        {
            var duration = e.End - e.Start;
            if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;

            if (!string.IsNullOrWhiteSpace(e.RecurrenceRule) && Recurrence.IsValid(e.RecurrenceRule))
            {
                foreach (var start in Recurrence.Occurrences(e.Start, duration, e.RecurrenceRule, e.ExceptionDates, rangeStart, rangeEnd))
                    result.Add(ToDto(e, start, start + duration, true));
            }
            else if (Overlaps(e.Start, e.End, rangeStart, rangeEnd))
            {
                result.Add(ToDto(e, e.Start, e.End, false));
            }
        }

        return result.OrderBy(o => o.Start).ThenByDescending(o => o.IsAllDay).ThenBy(o => o.Title).ToList();
    }

    public static bool Overlaps(DateTime start, DateTime end, DateTime rangeStart, DateTime rangeEnd) =>
        end > start ? start < rangeEnd && end > rangeStart : start >= rangeStart && start < rangeEnd;

    private static CalendarOccurrenceDto ToDto(CalendarEvent e, DateTime start, DateTime end, bool recurring) => new(
        OccurrenceId(e.Id, start),
        e.Id,
        start,
        start,
        end,
        e.IsAllDay,
        e.Title,
        e.Description,
        e.Location,
        e.Members.Select(m => m.UserId).ToList(),
        recurring,
        e.RecurrenceRule,
        e.ExternalCalendarId is not null,
        e.ExternalCalendar?.DisplayName,
        e.ExternalCalendar?.RemoteColor);
}
