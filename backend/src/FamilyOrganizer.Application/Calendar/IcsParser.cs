using Ical.Net.DataTypes;

namespace FamilyOrganizer.Application.Calendar;

/// <summary>An event read from an external iCalendar source, converted to household wall-clock time.</summary>
public record ParsedExternalEvent(
    string Uid,
    string? RecurrenceIdKey,
    DateTime? OriginalStart,
    string Title,
    string? Description,
    string? Location,
    DateTime Start,
    DateTime End,
    bool IsAllDay,
    string? RecurrenceRule,
    List<DateTime> ExceptionDates);

/// <summary>
/// Parses iCalendar (ICS) text into <see cref="ParsedExternalEvent"/>s. Times with a TZID or in UTC are
/// converted to the household time zone; floating times and dates are kept as-is.
/// Overrides (RECURRENCE-ID) become separate events and their original start is added to the series'
/// exception dates so the series doesn't show the occurrence twice. Cancelled events are dropped.
/// </summary>
public static class IcsParser
{
    public static IReadOnlyList<ParsedExternalEvent> Parse(IEnumerable<string> icsDocuments, string householdTimeZone)
    {
        var events = new List<ParsedExternalEvent>();
        var cancelledOccurrences = new List<(string Uid, DateTime Original)>();

        foreach (var text in icsDocuments)
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            Ical.Net.Calendar? calendar;
            try
            {
                calendar = Ical.Net.Calendar.Load(text);
            }
            catch
            {
                continue; // One malformed object shouldn't stop the whole sync.
            }
            if (calendar is null) continue;

            foreach (var evt in calendar.Events)
            {
                try
                {
                    var parsed = ParseEvent(evt, householdTimeZone);
                    if (parsed is null) continue;
                    if (!evt.IsActive)
                    {
                        if (parsed.OriginalStart is { } original) cancelledOccurrences.Add((parsed.Uid, original));
                        continue;
                    }
                    events.Add(parsed);
                }
                catch
                {
                    // Skip events Ical.Net can't interpret (e.g. unknown time zones).
                }
            }
        }

        // De-duplicate (the same object can appear in more than one response) and link overrides to their series.
        var unique = events
            .GroupBy(e => (e.Uid, e.RecurrenceIdKey))
            .Select(g => g.First())
            .ToList();

        var masters = unique.Where(e => e.RecurrenceIdKey is null && e.RecurrenceRule is not null).ToDictionary(e => e.Uid);
        foreach (var o in unique.Where(e => e.OriginalStart is not null))
            if (masters.TryGetValue(o.Uid, out var master) && !master.ExceptionDates.Contains(o.OriginalStart!.Value))
                master.ExceptionDates.Add(o.OriginalStart!.Value);
        foreach (var (uid, original) in cancelledOccurrences)
            if (masters.TryGetValue(uid, out var master) && !master.ExceptionDates.Contains(original))
                master.ExceptionDates.Add(original);

        return unique;
    }

    private static ParsedExternalEvent? ParseEvent(Ical.Net.CalendarComponents.CalendarEvent evt, string zone)
    {
        if (evt.DtStart is null || string.IsNullOrWhiteSpace(evt.Uid)) return null;

        var isAllDay = !evt.DtStart.HasTime;
        var start = ToLocal(evt.DtStart, zone);
        DateTime end;
        if (evt.DtEnd is not null) end = ToLocal(evt.DtEnd, zone);
        else if (evt.Duration is { } duration) end = ToLocal(evt.DtStart.Add(duration), zone);
        else end = isAllDay ? start.AddDays(1) : start;
        if (isAllDay && end <= start) end = start.AddDays(1);
        if (end < start) end = start;

        string? rule = null;
        var exceptions = new List<DateTime>();
        if (evt.RecurrenceIdentifier is null && evt.RecurrenceRule is { } pattern)
        {
            rule = SerializeRule(pattern, zone);
            foreach (var ex in evt.ExceptionDates.GetAllDates())
                exceptions.Add(ToLocal(ex, zone));
        }

        DateTime? originalStart = evt.RecurrenceIdentifier is null ? null : ToLocal(evt.RecurrenceIdentifier.StartTime, zone);

        return new ParsedExternalEvent(
            evt.Uid!,
            originalStart?.ToString("s"),
            originalStart,
            string.IsNullOrWhiteSpace(evt.Summary) ? "(No title)" : Truncate(evt.Summary.Trim(), 200),
            string.IsNullOrWhiteSpace(evt.Description) ? null : Truncate(evt.Description.Trim(), 4000),
            string.IsNullOrWhiteSpace(evt.Location) ? null : Truncate(evt.Location.Trim(), 300),
            start,
            end,
            isAllDay,
            rule,
            exceptions);
    }

    /// <summary>Wall-clock time in the household zone.</summary>
    public static DateTime ToLocal(CalDateTime value, string zone)
    {
        if (!value.HasTime) return value.Date.ToDateTime(TimeOnly.MinValue);
        var local = value.IsFloating ? value.Value : value.ToTimeZone(zone).Value;
        return DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
    }

    /// <summary>
    /// The app expands rules with a floating start, so UNTIL is converted to floating household time too
    /// (RFC 5545 requires UNTIL to match the DTSTART type).
    /// </summary>
    private static string? SerializeRule(RecurrenceRule pattern, string zone)
    {
        var copy = new RecurrencePattern(pattern.ToString()!);
        if (copy.Until is { } until)
        {
            var local = until.HasTime ? ToLocal(until, zone) : until.Date.ToDateTime(new TimeOnly(23, 59, 59));
            copy.Until = new CalDateTime(local, tzId: null);
        }
        var text = copy.ToString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
