using System.Globalization;
using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Application.Chores;

/// <summary>
/// How a chore repeats, as chosen in the UI.
/// Frequency: "none", "daily" (every Interval days), "weekly" (every Interval weeks on Weekdays),
/// "monthly" (on MonthDay; -1 = last day of the month).
/// </summary>
public record ChoreRepeatDto(string Frequency, int Interval = 1, IReadOnlyList<string>? Weekdays = null, int? MonthDay = null, DateOnly? EndDate = null)
{
    public bool Repeats => !string.Equals(Frequency, "none", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Converts between the UI repeat options and the RRULE stored on <see cref="Domain.Chores.ChoreSeries"/>.</summary>
public static class ChoreRepeat
{
    private static readonly string[] DayCodes = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"];
    private static readonly string[] DayNames = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    public static string ToRule(ChoreRepeatDto repeat, DateOnly startDate)
    {
        var interval = repeat.Interval;
        if (interval is < 1 or > 365) throw new ValidationException("Repeat interval must be between 1 and 365.");
        var intervalPart = interval > 1 ? $";INTERVAL={interval}" : "";

        switch (repeat.Frequency?.ToLowerInvariant())
        {
            case "daily":
                return $"FREQ=DAILY{intervalPart}";
            case "weekly":
            {
                var days = (repeat.Weekdays ?? [])
                    .Select(d => d.Trim().ToUpperInvariant())
                    .Distinct()
                    .ToList();
                if (days.Count == 0) days.Add(DayCodes[(int)startDate.DayOfWeek]);
                if (days.Any(d => !DayCodes.Contains(d))) throw new ValidationException("Unknown weekday.");
                var ordered = DayCodes.Where(days.Contains);
                return $"FREQ=WEEKLY{intervalPart};BYDAY={string.Join(',', ordered)}";
            }
            case "monthly":
            {
                var day = repeat.MonthDay ?? startDate.Day;
                if (day is 0 or < -1 or > 31) throw new ValidationException("Day of month must be 1-31 or last day.");
                return $"FREQ=MONTHLY{intervalPart};BYMONTHDAY={day}";
            }
            default:
                throw new ValidationException("Choose daily, weekly or monthly.");
        }
    }

    public static ChoreRepeatDto FromRule(string rule, DateOnly? endDate)
    {
        var parts = Parse(rule);
        var interval = parts.TryGetValue("INTERVAL", out var i) && int.TryParse(i, out var n) ? n : 1;
        return parts.GetValueOrDefault("FREQ") switch
        {
            "DAILY" => new ChoreRepeatDto("daily", interval, null, null, endDate),
            "WEEKLY" => new ChoreRepeatDto("weekly", interval, parts.GetValueOrDefault("BYDAY")?.Split(',') ?? [], null, endDate),
            "MONTHLY" => new ChoreRepeatDto("monthly", interval, null,
                int.TryParse(parts.GetValueOrDefault("BYMONTHDAY"), out var d) ? d : null, endDate),
            _ => new ChoreRepeatDto("none"),
        };
    }

    /// <summary>Human-readable summary, e.g. "Every Mon, Wed" or "Monthly on the 15th".</summary>
    public static string Summary(string rule, DateOnly? endDate = null)
    {
        var repeat = FromRule(rule, endDate);
        var text = repeat.Frequency switch
        {
            "daily" => repeat.Interval == 1 ? "Every day" : $"Every {repeat.Interval} days",
            "weekly" => WeeklySummary(repeat),
            "monthly" => (repeat.Interval == 1 ? "Monthly" : $"Every {repeat.Interval} months") + " on the " +
                         (repeat.MonthDay == -1 ? "last day" : Ordinal(repeat.MonthDay ?? 1)),
            _ => "Repeats",
        };
        if (endDate is { } end) text += $" until {end.ToString("MMM d", CultureInfo.InvariantCulture)}";
        return text;
    }

    private static string WeeklySummary(ChoreRepeatDto repeat)
    {
        var days = (repeat.Weekdays ?? []).Select(d => Array.IndexOf(DayCodes, d)).Where(i => i >= 0).Order().ToList();
        var names = days.Count == 7 ? "every day" : days.Count == 5 && !days.Contains(0) && !days.Contains(6) ? "weekdays" : string.Join(", ", days.Select(i => DayNames[i]));
        return repeat.Interval == 1 ? $"Every {names}" : $"Every {repeat.Interval} weeks on {names}";
    }

    private static Dictionary<string, string> Parse(string rule) =>
        Recurrence.Normalize(rule)
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0].ToUpperInvariant(), p => p[1].ToUpperInvariant());

    private static string Ordinal(int n) => n switch
    {
        11 or 12 or 13 => $"{n}th",
        _ when n % 10 == 1 => $"{n}st",
        _ when n % 10 == 2 => $"{n}nd",
        _ when n % 10 == 3 => $"{n}rd",
        _ => $"{n}th",
    };
}
