using System.Xml.Linq;
using FamilyOrganizer.Application.Calendar;

namespace FamilyOrganizer.Infrastructure.Calendar;

/// <summary>Builds CalDAV request bodies and reads 207 multistatus responses.</summary>
public static class CalDavXml
{
    public static readonly XNamespace Dav = "DAV:";
    public static readonly XNamespace CalDav = "urn:ietf:params:xml:ns:caldav";
    public static readonly XNamespace Apple = "http://apple.com/ns/ical/";

    public const string CurrentUserPrincipalRequest =
        """<?xml version="1.0" encoding="utf-8"?><d:propfind xmlns:d="DAV:"><d:prop><d:current-user-principal/></d:prop></d:propfind>""";

    public const string CalendarHomeRequest =
        """<?xml version="1.0" encoding="utf-8"?><d:propfind xmlns:d="DAV:" xmlns:c="urn:ietf:params:xml:ns:caldav"><d:prop><c:calendar-home-set/></d:prop></d:propfind>""";

    public const string ListCalendarsRequest =
        """<?xml version="1.0" encoding="utf-8"?><d:propfind xmlns:d="DAV:" xmlns:c="urn:ietf:params:xml:ns:caldav" xmlns:a="http://apple.com/ns/ical/"><d:prop><d:resourcetype/><d:displayname/><a:calendar-color/><c:supported-calendar-component-set/></d:prop></d:propfind>""";

    public static string EventsQuery(DateTime fromUtc, DateTime toUtc) =>
        $"""<?xml version="1.0" encoding="utf-8"?><c:calendar-query xmlns:d="DAV:" xmlns:c="urn:ietf:params:xml:ns:caldav"><d:prop><d:getetag/><c:calendar-data/></d:prop><c:filter><c:comp-filter name="VCALENDAR"><c:comp-filter name="VEVENT"><c:time-range start="{fromUtc:yyyyMMdd'T'HHmmss'Z'}" end="{toUtc:yyyyMMdd'T'HHmmss'Z'}"/></c:comp-filter></c:comp-filter></c:filter></c:calendar-query>""";

    /// <summary>The first href inside the given property (e.g. current-user-principal), resolved against the request URL.</summary>
    public static Uri? FindHref(XDocument doc, XName property, Uri baseUri)
    {
        var href = SuccessfulProps(doc.Root)
            .SelectMany(p => p.Elements(property))
            .SelectMany(p => p.Elements(Dav + "href"))
            .Select(h => h.Value.Trim())
            .FirstOrDefault(h => h.Length > 0);
        return href is null ? null : new Uri(baseUri, href);
    }

    /// <summary>Calendar collections that can hold events.</summary>
    public static IReadOnlyList<RemoteCalendarInfo> ParseCalendars(XDocument doc, Uri baseUri)
    {
        var result = new List<RemoteCalendarInfo>();
        foreach (var response in doc.Root?.Elements(Dav + "response") ?? [])
        {
            var href = response.Element(Dav + "href")?.Value.Trim();
            if (string.IsNullOrEmpty(href)) continue;
            var props = SuccessfulProps(response).ToList();

            var isCalendar = props.Any(p => p.Element(Dav + "resourcetype")?.Element(CalDav + "calendar") is not null);
            if (!isCalendar) continue;

            var components = props.SelectMany(p => p.Elements(CalDav + "supported-calendar-component-set"))
                .SelectMany(s => s.Elements(CalDav + "comp"))
                .Select(c => (string?)c.Attribute("name"))
                .ToList();
            if (components.Count > 0 && !components.Contains("VEVENT", StringComparer.OrdinalIgnoreCase)) continue;

            var url = new Uri(baseUri, href).ToString();
            var name = props.Select(p => p.Element(Dav + "displayname")?.Value.Trim()).FirstOrDefault(n => !string.IsNullOrEmpty(n))
                ?? Uri.UnescapeDataString(href.TrimEnd('/').Split('/').Last());
            var color = NormalizeColor(props.Select(p => p.Element(Apple + "calendar-color")?.Value).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)));
            result.Add(new RemoteCalendarInfo(url, name, color));
        }
        return result;
    }

    /// <summary>The iCalendar text of each event object in a calendar-query (REPORT) response.</summary>
    public static IReadOnlyList<string> ParseCalendarData(XDocument doc) =>
        SuccessfulProps(doc.Root)
            .SelectMany(p => p.Elements(CalDav + "calendar-data"))
            .Select(d => d.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToList();

    /// <summary>Apple colors look like "#FF2968FF" (RGBA); the app uses "#rrggbb".</summary>
    public static string? NormalizeColor(string? color)
    {
        color = color?.Trim();
        if (string.IsNullOrEmpty(color) || color[0] != '#' || color.Length < 7) return null;
        var hex = color[..7];
        return hex.Skip(1).All(Uri.IsHexDigit) ? hex.ToLowerInvariant() : null;
    }

    /// <summary>prop elements from propstats whose status is 2xx (or that have no status).</summary>
    private static IEnumerable<XElement> SuccessfulProps(XElement? scope)
    {
        if (scope is null) return [];
        return scope.Descendants(Dav + "propstat")
            .Where(ps =>
            {
                var status = ps.Element(Dav + "status")?.Value;
                return status is null || status.Contains(" 2");
            })
            .Select(ps => ps.Element(Dav + "prop"))
            .OfType<XElement>();
    }
}
