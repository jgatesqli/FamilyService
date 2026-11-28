using System.Xml.Linq;
using FamilyOrganizer.Infrastructure.Calendar;

namespace FamilyOrganizer.Tests.Calendar;

public class CalDavXmlTests
{
    private static readonly Uri Base = new("https://p42-caldav.icloud.com/123456/principal/");

    [Fact]
    public void Finds_principal_href_relative_to_request()
    {
        var doc = XDocument.Parse("""
            <multistatus xmlns="DAV:">
              <response>
                <href>/</href>
                <propstat>
                  <prop><current-user-principal><href>/123456/principal/</href></current-user-principal></prop>
                  <status>HTTP/1.1 200 OK</status>
                </propstat>
              </response>
            </multistatus>
            """);

        var href = CalDavXml.FindHref(doc, CalDavXml.Dav + "current-user-principal", new Uri("https://caldav.icloud.com/"));
        Assert.Equal("https://caldav.icloud.com/123456/principal/", href?.ToString());
    }

    [Fact]
    public void Finds_calendar_home_with_absolute_href_and_prefixes()
    {
        var doc = XDocument.Parse("""
            <d:multistatus xmlns:d="DAV:" xmlns:cal="urn:ietf:params:xml:ns:caldav">
              <d:response>
                <d:href>/123456/principal/</d:href>
                <d:propstat>
                  <d:prop><cal:calendar-home-set><d:href xmlns:d="DAV:">https://p42-caldav.icloud.com:443/123456/calendars/</d:href></cal:calendar-home-set></d:prop>
                  <d:status>HTTP/1.1 200 OK</d:status>
                </d:propstat>
              </d:response>
            </d:multistatus>
            """);

        var href = CalDavXml.FindHref(doc, CalDavXml.CalDav + "calendar-home-set", Base);
        Assert.Equal("https://p42-caldav.icloud.com/123456/calendars/", href?.ToString());
    }

    [Fact]
    public void Ignores_not_found_propstats()
    {
        var doc = XDocument.Parse("""
            <multistatus xmlns="DAV:">
              <response>
                <href>/</href>
                <propstat>
                  <prop><current-user-principal/></prop>
                  <status>HTTP/1.1 404 Not Found</status>
                </propstat>
              </response>
            </multistatus>
            """);
        Assert.Null(CalDavXml.FindHref(doc, CalDavXml.Dav + "current-user-principal", Base));
    }

    [Fact]
    public void Lists_event_calendars_only()
    {
        var doc = XDocument.Parse("""
            <multistatus xmlns="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav" xmlns:A="http://apple.com/ns/ical/">
              <response>
                <href>/123456/calendars/</href>
                <propstat><prop><resourcetype><collection/></resourcetype></prop><status>HTTP/1.1 200 OK</status></propstat>
              </response>
              <response>
                <href>/123456/calendars/home/</href>
                <propstat>
                  <prop>
                    <resourcetype><collection/><C:calendar/></resourcetype>
                    <displayname>Home</displayname>
                    <A:calendar-color>#FF2968FF</A:calendar-color>
                    <C:supported-calendar-component-set><C:comp name="VEVENT"/></C:supported-calendar-component-set>
                  </prop>
                  <status>HTTP/1.1 200 OK</status>
                </propstat>
              </response>
              <response>
                <href>/123456/calendars/tasks/</href>
                <propstat>
                  <prop>
                    <resourcetype><collection/><C:calendar/></resourcetype>
                    <displayname>Reminders</displayname>
                    <C:supported-calendar-component-set><C:comp name="VTODO"/></C:supported-calendar-component-set>
                  </prop>
                  <status>HTTP/1.1 200 OK</status>
                </propstat>
              </response>
              <response>
                <href>/123456/calendars/Family%20Shared/</href>
                <propstat>
                  <prop><resourcetype><collection/><C:calendar/></resourcetype></prop>
                  <status>HTTP/1.1 200 OK</status>
                </propstat>
                <propstat>
                  <prop><displayname/></prop>
                  <status>HTTP/1.1 404 Not Found</status>
                </propstat>
              </response>
            </multistatus>
            """);

        var calendars = CalDavXml.ParseCalendars(doc, Base);
        Assert.Equal(2, calendars.Count);
        Assert.Equal("Home", calendars[0].DisplayName);
        Assert.Equal("#ff2968", calendars[0].Color);
        Assert.Equal("https://p42-caldav.icloud.com/123456/calendars/home/", calendars[0].Url);
        Assert.Equal("Family Shared", calendars[1].DisplayName);
        Assert.Null(calendars[1].Color);
    }

    [Fact]
    public void Reads_calendar_data_from_report()
    {
        var doc = XDocument.Parse("""
            <multistatus xmlns="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav">
              <response>
                <href>/123456/calendars/home/a.ics</href>
                <propstat>
                  <prop><getetag>"1"</getetag><C:calendar-data>BEGIN:VCALENDAR
            END:VCALENDAR</C:calendar-data></prop>
                  <status>HTTP/1.1 200 OK</status>
                </propstat>
              </response>
              <response>
                <href>/123456/calendars/home/b.ics</href>
                <propstat>
                  <prop><getetag>"2"</getetag><C:calendar-data><![CDATA[BEGIN:VCALENDAR
            END:VCALENDAR]]></C:calendar-data></prop>
                  <status>HTTP/1.1 200 OK</status>
                </propstat>
              </response>
            </multistatus>
            """);

        var data = CalDavXml.ParseCalendarData(doc);
        Assert.Equal(2, data.Count);
        Assert.All(data, d => Assert.StartsWith("BEGIN:VCALENDAR", d));
    }

    [Fact]
    public void Events_query_uses_utc_range()
    {
        var xml = CalDavXml.EventsQuery(new DateTime(2026, 1, 2, 3, 4, 5), new DateTime(2027, 1, 1));
        Assert.Contains("start=\"20260102T030405Z\"", xml);
        Assert.Contains("end=\"20270101T000000Z\"", xml);
        XDocument.Parse(xml); // well-formed
    }

    [Theory]
    [InlineData("#FF2968FF", "#ff2968")]
    [InlineData("#1badf8", "#1badf8")]
    [InlineData("red", null)]
    [InlineData(null, null)]
    public void Normalizes_colors(string? input, string? expected) => Assert.Equal(expected, CalDavXml.NormalizeColor(input));
}
