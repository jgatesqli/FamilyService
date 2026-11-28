using FamilyOrganizer.Application.Chores;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Chores;

namespace FamilyOrganizer.Tests.Chores;

public class ChoreRepeatTests
{
    private static readonly DateOnly Saturday = new(2026, 11, 28);

    [Theory]
    [InlineData("daily", 1, null, null, "FREQ=DAILY")]
    [InlineData("daily", 3, null, null, "FREQ=DAILY;INTERVAL=3")]
    [InlineData("weekly", 1, "WE,MO", null, "FREQ=WEEKLY;BYDAY=MO,WE")]
    [InlineData("weekly", 2, "", null, "FREQ=WEEKLY;INTERVAL=2;BYDAY=SA")]
    [InlineData("monthly", 1, null, 15, "FREQ=MONTHLY;BYMONTHDAY=15")]
    [InlineData("monthly", 1, null, -1, "FREQ=MONTHLY;BYMONTHDAY=-1")]
    public void Builds_rules(string frequency, int interval, string? days, int? monthDay, string expected)
    {
        var repeat = new ChoreRepeatDto(frequency, interval, days?.Split(',', StringSplitOptions.RemoveEmptyEntries), monthDay);
        var rule = ChoreRepeat.ToRule(repeat, Saturday);
        Assert.Equal(expected, rule);
        Assert.True(Recurrence.IsValid(rule));
    }

    [Fact]
    public void Round_trips_weekly_rule()
    {
        var repeat = ChoreRepeat.FromRule("FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,FR", new DateOnly(2027, 1, 1));
        Assert.Equal("weekly", repeat.Frequency);
        Assert.Equal(2, repeat.Interval);
        Assert.Equal(["MO", "FR"], repeat.Weekdays);
        Assert.Equal(new DateOnly(2027, 1, 1), repeat.EndDate);
    }

    [Theory]
    [InlineData("FREQ=DAILY", "Every day")]
    [InlineData("FREQ=DAILY;INTERVAL=3", "Every 3 days")]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,WE", "Every Mon, Wed")]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR", "Every weekdays")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;BYDAY=SA", "Every 2 weeks on Sat")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=1", "Monthly on the 1st")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=22", "Monthly on the 22nd")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=-1", "Monthly on the last day")]
    public void Summarizes(string rule, string expected) => Assert.Equal(expected, ChoreRepeat.Summary(rule));

    [Fact]
    public void Invalid_options_are_rejected()
    {
        Assert.Throws<ValidationException>(() => ChoreRepeat.ToRule(new ChoreRepeatDto("hourly"), Saturday));
        Assert.Throws<ValidationException>(() => ChoreRepeat.ToRule(new ChoreRepeatDto("daily", 0), Saturday));
        Assert.Throws<ValidationException>(() => ChoreRepeat.ToRule(new ChoreRepeatDto("weekly", 1, ["XX"]), Saturday));
    }
}

public class ChoreGeneratorTests
{
    private static readonly DateOnly Today = new(2026, 11, 28); // Saturday

    private static ChoreSeries Series(string rule, DateOnly start, DateOnly? generatedThrough = null, DateOnly? end = null) => new()
    {
        Title = "Trash",
        RecurrenceRule = rule,
        StartDate = start,
        GeneratedThrough = generatedThrough,
        EndDate = end,
    };

    [Fact]
    public void New_daily_series_generates_fourteen_days_ahead()
    {
        var dates = ChoreGenerator.DatesToGenerate(Series("FREQ=DAILY", Today), Today);
        Assert.Equal(15, dates.Count); // today + 14
        Assert.Equal(Today, dates[0]);
        Assert.Equal(Today.AddDays(14), dates[^1]);
    }

    [Fact]
    public void Only_new_dates_after_generated_through()
    {
        var dates = ChoreGenerator.DatesToGenerate(Series("FREQ=DAILY", Today.AddDays(-30), Today.AddDays(13)), Today);
        Assert.Equal([Today.AddDays(14)], dates);
    }

    [Fact]
    public void Weekly_series_only_on_chosen_days()
    {
        var dates = ChoreGenerator.DatesToGenerate(Series("FREQ=WEEKLY;BYDAY=MO,TH", Today), Today);
        Assert.All(dates, d => Assert.Contains(d.DayOfWeek, new[] { DayOfWeek.Monday, DayOfWeek.Thursday }));
        Assert.Equal(4, dates.Count);
    }

    [Fact]
    public void End_date_limits_generation()
    {
        var dates = ChoreGenerator.DatesToGenerate(Series("FREQ=DAILY", Today, end: Today.AddDays(2)), Today);
        Assert.Equal(3, dates.Count);
    }

    [Fact]
    public void Catch_up_after_downtime_is_limited_to_a_week()
    {
        var dates = ChoreGenerator.DatesToGenerate(Series("FREQ=DAILY", Today.AddDays(-60), Today.AddDays(-40)), Today);
        Assert.Equal(Today.AddDays(-ChoreGenerator.MaxCatchUpDays), dates[0]);
    }

    [Fact]
    public void Inactive_series_generates_nothing()
    {
        var series = Series("FREQ=DAILY", Today);
        series.IsActive = false;
        Assert.Empty(ChoreGenerator.DatesToGenerate(series, Today));
    }

    [Fact]
    public void Future_start_date_is_respected()
    {
        var dates = ChoreGenerator.DatesToGenerate(Series("FREQ=DAILY", Today.AddDays(10)), Today);
        Assert.Equal(Today.AddDays(10), dates[0]);
        Assert.Equal(5, dates.Count);
    }
}
