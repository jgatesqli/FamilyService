using FamilyOrganizer.Application.Calendar;

namespace FamilyOrganizer.Tests.Calendar;

public class IcsParserTests
{
    private const string Zone = "America/Denver";

    private static string Wrap(string body) =>
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Test//EN\r\n" + body.Replace("\n", "\r\n") + "END:VCALENDAR\r\n";

    [Fact]
    public void Utc_times_are_converted_to_household_zone()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:one@test
            DTSTAMP:20261101T000000Z
            DTSTART:20261110T180000Z
            DTEND:20261110T190000Z
            SUMMARY:Dentist
            LOCATION:Main St
            END:VEVENT

            """);

        var e = Assert.Single(IcsParser.Parse([ics], Zone));
        Assert.Equal("Dentist", e.Title);
        Assert.Equal("Main St", e.Location);
        Assert.Equal(new DateTime(2026, 11, 10, 11, 0, 0), e.Start); // MST = UTC-7
        Assert.Equal(new DateTime(2026, 11, 10, 12, 0, 0), e.End);
        Assert.False(e.IsAllDay);
        Assert.Null(e.RecurrenceRule);
    }

    [Fact]
    public void Tzid_times_are_converted_to_household_zone()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:ny@test
            DTSTAMP:20261101T000000Z
            DTSTART;TZID=America/New_York:20261110T090000
            DTEND;TZID=America/New_York:20261110T100000
            SUMMARY:Call
            END:VEVENT

            """);

        var e = Assert.Single(IcsParser.Parse([ics], Zone));
        Assert.Equal(new DateTime(2026, 11, 10, 7, 0, 0), e.Start);
    }

    [Fact]
    public void All_day_events_keep_dates()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:allday@test
            DTSTAMP:20261101T000000Z
            DTSTART;VALUE=DATE:20261126
            DTEND;VALUE=DATE:20261128
            SUMMARY:Thanksgiving break
            END:VEVENT

            """);

        var e = Assert.Single(IcsParser.Parse([ics], Zone));
        Assert.True(e.IsAllDay);
        Assert.Equal(new DateTime(2026, 11, 26), e.Start);
        Assert.Equal(new DateTime(2026, 11, 28), e.End);
    }

    [Fact]
    public void All_day_without_end_lasts_one_day()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:bday@test
            DTSTAMP:20261101T000000Z
            DTSTART;VALUE=DATE:20261205
            SUMMARY:Birthday
            END:VEVENT

            """);

        var e = Assert.Single(IcsParser.Parse([ics], Zone));
        Assert.Equal(new DateTime(2026, 12, 6), e.End);
    }

    [Fact]
    public void Recurring_event_with_exdate_and_override()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:weekly@test
            DTSTAMP:20261101T000000Z
            DTSTART;TZID=America/Denver:20261102T170000
            DTEND;TZID=America/Denver:20261102T180000
            RRULE:FREQ=WEEKLY;BYDAY=MO;UNTIL=20261231T235959Z
            EXDATE;TZID=America/Denver:20261109T170000
            SUMMARY:Soccer
            END:VEVENT
            BEGIN:VEVENT
            UID:weekly@test
            DTSTAMP:20261101T000000Z
            RECURRENCE-ID;TZID=America/Denver:20261116T170000
            DTSTART;TZID=America/Denver:20261116T180000
            DTEND;TZID=America/Denver:20261116T190000
            SUMMARY:Soccer (late)
            END:VEVENT

            """);

        var events = IcsParser.Parse([ics], Zone);
        Assert.Equal(2, events.Count);

        var master = events.Single(e => e.RecurrenceIdKey is null);
        Assert.NotNull(master.RecurrenceRule);
        Assert.Contains("FREQ=WEEKLY", master.RecurrenceRule);
        Assert.DoesNotContain("Z", master.RecurrenceRule!.Split("UNTIL=").Last()); // UNTIL made floating
        Assert.Contains(new DateTime(2026, 11, 9, 17, 0, 0), master.ExceptionDates);
        Assert.Contains(new DateTime(2026, 11, 16, 17, 0, 0), master.ExceptionDates);

        var moved = events.Single(e => e.RecurrenceIdKey is not null);
        Assert.Equal(new DateTime(2026, 11, 16, 17, 0, 0), moved.OriginalStart);
        Assert.Equal(new DateTime(2026, 11, 16, 18, 0, 0), moved.Start);

        // The stored rule must expand with the app's recurrence engine.
        var occurrences = FamilyOrganizer.Application.Common.Recurrence.Occurrences(
            master.Start, master.End - master.Start, master.RecurrenceRule!, master.ExceptionDates,
            new DateTime(2026, 11, 1), new DateTime(2026, 12, 1)).ToList();
        Assert.Equal([new DateTime(2026, 11, 2, 17, 0, 0), new DateTime(2026, 11, 23, 17, 0, 0), new DateTime(2026, 11, 30, 17, 0, 0)], occurrences);
    }

    [Fact]
    public void Cancelled_events_are_dropped_and_cancelled_occurrences_excluded()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:daily@test
            DTSTAMP:20261101T000000Z
            DTSTART:20261101T150000
            DTEND:20261101T153000
            RRULE:FREQ=DAILY;COUNT=5
            SUMMARY:Walk dog
            END:VEVENT
            BEGIN:VEVENT
            UID:daily@test
            DTSTAMP:20261101T000000Z
            RECURRENCE-ID:20261103T150000
            DTSTART:20261103T150000
            DTEND:20261103T153000
            STATUS:CANCELLED
            SUMMARY:Walk dog
            END:VEVENT
            BEGIN:VEVENT
            UID:gone@test
            DTSTAMP:20261101T000000Z
            DTSTART:20261105T100000
            STATUS:CANCELLED
            SUMMARY:Cancelled
            END:VEVENT

            """);

        var e = Assert.Single(IcsParser.Parse([ics], Zone));
        Assert.Equal("daily@test", e.Uid);
        Assert.Equal(new DateTime(2026, 11, 1, 15, 0, 0), e.Start); // floating stays as-is
        Assert.Contains(new DateTime(2026, 11, 3, 15, 0, 0), e.ExceptionDates);
    }

    [Fact]
    public void Malformed_documents_are_skipped()
    {
        var good = Wrap("""
            BEGIN:VEVENT
            UID:ok@test
            DTSTAMP:20261101T000000Z
            DTSTART:20261110T100000
            SUMMARY:Fine
            END:VEVENT

            """);
        var events = IcsParser.Parse(["this is not ics", good, ""], Zone);
        Assert.Equal("Fine", Assert.Single(events).Title);
    }

    [Fact]
    public void Duplicate_objects_are_merged()
    {
        var ics = Wrap("""
            BEGIN:VEVENT
            UID:dup@test
            DTSTAMP:20261101T000000Z
            DTSTART:20261110T100000
            SUMMARY:Once
            END:VEVENT

            """);
        Assert.Single(IcsParser.Parse([ics, ics], Zone));
    }
}
