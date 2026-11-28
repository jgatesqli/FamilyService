using FamilyOrganizer.Application.Calendar;
using FamilyOrganizer.Domain.Calendar;

namespace FamilyOrganizer.Tests.Calendar;

public class CalendarExpanderTests
{
    private static readonly DateTime RangeStart = new(2026, 11, 9);
    private static readonly DateTime RangeEnd = new(2026, 11, 16);

    [Fact]
    public void Single_events_inside_range_are_returned()
    {
        var inside = new CalendarEvent { Title = "In", Start = new(2026, 11, 10, 9, 0, 0), End = new(2026, 11, 10, 10, 0, 0) };
        var before = new CalendarEvent { Title = "Before", Start = new(2026, 11, 8, 9, 0, 0), End = new(2026, 11, 8, 10, 0, 0) };
        var spanning = new CalendarEvent { Title = "Trip", Start = new(2026, 11, 7), End = new(2026, 11, 11), IsAllDay = true };

        var result = CalendarExpander.Expand([inside, before, spanning], RangeStart, RangeEnd);

        Assert.Equal(["Trip", "In"], result.Select(r => r.Title));
    }

    [Fact]
    public void Recurring_events_expand_with_unique_ids()
    {
        var weekly = new CalendarEvent
        {
            Title = "Piano",
            Start = new(2026, 11, 2, 16, 0, 0),
            End = new(2026, 11, 2, 17, 0, 0),
            RecurrenceRule = "FREQ=DAILY;INTERVAL=2",
            ExceptionDates = [new(2026, 11, 12, 16, 0, 0)],
            Members = [new CalendarEventMember { UserId = Guid.NewGuid() }],
        };

        var result = CalendarExpander.Expand([weekly], RangeStart, RangeEnd);

        // Every other day from Nov 2: 10, (12 excluded), 14
        Assert.Equal([new DateTime(2026, 11, 10, 16, 0, 0), new DateTime(2026, 11, 14, 16, 0, 0)], result.Select(r => r.Start));
        Assert.All(result, r => Assert.True(r.IsRecurring));
        Assert.All(result, r => Assert.Single(r.MemberIds));
        Assert.Equal(result.Count, result.Select(r => r.Id).Distinct().Count());
        Assert.Equal(new DateTime(2026, 11, 14, 17, 0, 0), result[1].End);
    }

    [Fact]
    public void External_events_carry_source()
    {
        var calendar = new ExternalCalendar { DisplayName = "School", RemoteColor = "#123456" };
        var e = new CalendarEvent
        {
            Title = "Field trip",
            Start = new(2026, 11, 12),
            End = new(2026, 11, 13),
            IsAllDay = true,
            ExternalCalendarId = calendar.Id,
            ExternalCalendar = calendar,
        };

        var r = Assert.Single(CalendarExpander.Expand([e], RangeStart, RangeEnd));
        Assert.True(r.IsExternal);
        Assert.Equal("School", r.SourceName);
        Assert.Equal("#123456", r.SourceColor);
    }

    [Fact]
    public void Zero_length_events_are_included_on_their_day()
    {
        var reminder = new CalendarEvent { Title = "Reminder", Start = new(2026, 11, 9, 0, 0, 0), End = new(2026, 11, 9, 0, 0, 0) };
        Assert.Single(CalendarExpander.Expand([reminder], RangeStart, RangeEnd));
    }
}
