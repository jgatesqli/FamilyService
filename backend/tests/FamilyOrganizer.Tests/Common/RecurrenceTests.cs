using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Tests.Common;

public class RecurrenceTests
{
    [Fact]
    public void Weekly_rule_expands_within_range()
    {
        var start = new DateTime(2026, 11, 2, 18, 0, 0); // Monday
        var occurrences = Recurrence.Occurrences(
            start, TimeSpan.FromHours(1), "FREQ=WEEKLY;BYDAY=MO,WE", null,
            new DateTime(2026, 11, 9), new DateTime(2026, 11, 16)).ToList();

        Assert.Equal([new DateTime(2026, 11, 9, 18, 0, 0), new DateTime(2026, 11, 11, 18, 0, 0)], occurrences);
    }

    [Fact]
    public void Exception_dates_are_skipped()
    {
        var start = new DateTime(2026, 11, 1, 9, 0, 0);
        var occurrences = Recurrence.Occurrences(
            start, TimeSpan.FromMinutes(30), "FREQ=DAILY", [new DateTime(2026, 11, 2, 9, 0, 0)],
            new DateTime(2026, 11, 1), new DateTime(2026, 11, 4)).ToList();

        Assert.Equal([new DateTime(2026, 11, 1, 9, 0, 0), new DateTime(2026, 11, 3, 9, 0, 0)], occurrences);
    }

    [Fact]
    public void Occurrence_overlapping_range_start_is_included()
    {
        // A multi-day event that started before the range but is still running.
        var start = new DateTime(2026, 11, 1, 0, 0, 0);
        var occurrences = Recurrence.Occurrences(
            start, TimeSpan.FromDays(3), "FREQ=WEEKLY", null,
            new DateTime(2026, 11, 2), new DateTime(2026, 11, 3)).ToList();

        Assert.Equal([start], occurrences);
    }

    [Fact]
    public void Wall_clock_time_is_kept_across_daylight_saving()
    {
        // US DST ends Nov 1, 2026; a 6pm event stays at 6pm.
        var start = new DateTime(2026, 10, 30, 18, 0, 0);
        var occurrences = Recurrence.Occurrences(
            start, TimeSpan.FromHours(1), "FREQ=DAILY;COUNT=4", null,
            new DateTime(2026, 10, 1), new DateTime(2026, 12, 1)).ToList();

        Assert.All(occurrences, o => Assert.Equal(18, o.Hour));
        Assert.Equal(4, occurrences.Count);
    }

    [Fact]
    public void Dates_for_every_three_days()
    {
        var dates = Recurrence.Dates(new DateOnly(2026, 11, 1), "FREQ=DAILY;INTERVAL=3", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 10)).ToList();
        Assert.Equal([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 4), new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 10)], dates);
    }

    [Theory]
    [InlineData("FREQ=WEEKLY;BYDAY=MO", true)]
    [InlineData("RRULE:FREQ=MONTHLY;BYMONTHDAY=15", true)]
    [InlineData("nonsense", false)]
    [InlineData("", false)]
    public void Validates_rules(string rule, bool valid) => Assert.Equal(valid, Recurrence.IsValid(rule));
}
