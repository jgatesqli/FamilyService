using Ical.Net.DataTypes;

namespace FamilyOrganizer.Application.Common;

/// <summary>
/// Expands iCalendar RRULEs. All times are floating wall-clock times in the household time zone,
/// which keeps "every Monday at 6pm" at 6pm across daylight-saving changes.
/// </summary>
public static class Recurrence
{
    /// <summary>Hard stop so a bad rule can never loop forever.</summary>
    private const int MaxOccurrences = 5000;

    public static bool IsValid(string? rule)
    {
        if (string.IsNullOrWhiteSpace(rule)) return false;
        try
        {
            var pattern = new RecurrencePattern(Normalize(rule));
            return pattern.Frequency is >= Ical.Net.FrequencyType.Secondly and <= Ical.Net.FrequencyType.Yearly;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Strips an optional "RRULE:" prefix.</summary>
    public static string Normalize(string rule)
    {
        rule = rule.Trim();
        return rule.StartsWith("RRULE:", StringComparison.OrdinalIgnoreCase) ? rule[6..] : rule;
    }

    /// <summary>
    /// Occurrence start times of a series whose occurrences overlap [rangeStart, rangeEnd).
    /// </summary>
    public static IEnumerable<DateTime> Occurrences(
        DateTime seriesStart,
        TimeSpan duration,
        string rule,
        IEnumerable<DateTime>? exceptionDates,
        DateTime rangeStart,
        DateTime rangeEnd)
    {
        var evt = new Ical.Net.CalendarComponents.CalendarEvent
        {
            DtStart = new CalDateTime(seriesStart, tzId: null),
        };
        evt.RecurrenceRule = new RecurrencePattern(Normalize(rule));

        var excluded = new HashSet<DateTime>(exceptionDates ?? []);
        var searchFrom = rangeStart - duration;
        if (searchFrom < seriesStart) searchFrom = seriesStart;

        var count = 0;
        foreach (var occ in evt.GetOccurrences(new CalDateTime(searchFrom, tzId: null)))
        {
            var start = occ.Period.StartTime.Value;
            if (start >= rangeEnd || ++count > MaxOccurrences) yield break;
            if (start + duration <= rangeStart && duration > TimeSpan.Zero) continue;
            if (start < rangeStart && duration == TimeSpan.Zero) continue;
            if (excluded.Contains(start)) continue;
            yield return DateTime.SpecifyKind(start, DateTimeKind.Unspecified);
        }
    }

    /// <summary>Dates on which a date-based series (e.g. chores) occurs within [from, to] inclusive.</summary>
    public static IEnumerable<DateOnly> Dates(DateOnly seriesStart, string rule, DateOnly from, DateOnly to) =>
        Occurrences(
                seriesStart.ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero,
                rule,
                null,
                from.ToDateTime(TimeOnly.MinValue),
                to.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .Select(DateOnly.FromDateTime);
}
