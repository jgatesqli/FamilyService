using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using FamilyOrganizer.Application.Calendar;
using FamilyOrganizer.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Infrastructure.Calendar;

/// <summary>
/// Read-only CalDAV client (RFC 4791) that works with Apple iCloud and standard servers (Nextcloud, Radicale, ...).
/// Redirects are followed manually so PROPFIND/REPORT keep their method, body and credentials (iCloud redirects
/// to a per-user partition host).
/// </summary>
[Service(ServiceLifetime.Singleton)]
public class CalDavClient : ICalDavClient
{
    private const int MaxRedirects = 5;

    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        AutomaticDecompression = DecompressionMethods.All,
    })
    {
        Timeout = TimeSpan.FromSeconds(60),
    };

    private static readonly HttpMethod PropFind = new("PROPFIND");
    private static readonly HttpMethod Report = new("REPORT");

    public async Task<IReadOnlyList<RemoteCalendarInfo>> DiscoverCalendarsAsync(string serverUrl, string username, string password, CancellationToken ct)
    {
        var root = new Uri(serverUrl);

        // 1. Who am I? Fall back to the well-known URL, then to treating the server URL as the calendar home.
        var (doc, url) = await SendAsync(PropFind, root, CalDavXml.CurrentUserPrincipalRequest, "0", username, password, ct, tolerateNotFound: true);
        var principal = doc is null ? null : CalDavXml.FindHref(doc, CalDavXml.Dav + "current-user-principal", url);
        if (principal is null)
        {
            (doc, url) = await SendAsync(PropFind, new Uri(root, "/.well-known/caldav"), CalDavXml.CurrentUserPrincipalRequest, "0", username, password, ct, tolerateNotFound: true);
            principal = doc is null ? null : CalDavXml.FindHref(doc, CalDavXml.Dav + "current-user-principal", url);
        }

        // 2. Where are my calendars?
        var home = root;
        if (principal is not null)
        {
            (doc, url) = await SendAsync(PropFind, principal, CalDavXml.CalendarHomeRequest, "0", username, password, ct);
            home = (doc is null ? null : CalDavXml.FindHref(doc, CalDavXml.CalDav + "calendar-home-set", url)) ?? principal;
        }

        // 3. List calendar collections.
        (doc, url) = await SendAsync(PropFind, home, CalDavXml.ListCalendarsRequest, "1", username, password, ct);
        var calendars = doc is null ? [] : CalDavXml.ParseCalendars(doc, url);
        if (calendars.Count == 0) throw new CalendarSyncException("Connected, but no calendars were found for this account.");
        return calendars;
    }

    public async Task<IReadOnlyList<string>> FetchEventsAsync(string calendarUrl, string username, string password, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var (doc, _) = await SendAsync(Report, new Uri(calendarUrl), CalDavXml.EventsQuery(fromUtc, toUtc), "1", username, password, ct);
        return doc is null ? [] : CalDavXml.ParseCalendarData(doc);
    }

    private static async Task<(XDocument? Doc, Uri Url)> SendAsync(
        HttpMethod method, Uri url, string body, string depth, string username, string password, CancellationToken ct, bool tolerateNotFound = false)
    {
        var auth = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}")));

        for (var attempt = 0; attempt <= MaxRedirects; attempt++)
        {
            using var request = new HttpRequestMessage(method, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/xml"),
            };
            request.Headers.Authorization = auth;
            request.Headers.Add("Depth", depth);
            request.Headers.UserAgent.ParseAdd("FamilyOrganizer/1.0");

            HttpResponseMessage response;
            try
            {
                response = await Http.SendAsync(request, ct);
            }
            catch (HttpRequestException ex)
            {
                throw new CalendarSyncException($"Couldn't reach {url.Host}. Check the internet connection.", inner: ex);
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new CalendarSyncException($"{url.Host} didn't respond in time.", inner: ex);
            }

            using (response)
            {
                var status = (int)response.StatusCode;
                if (status is >= 300 and < 400 && response.Headers.Location is { } location)
                {
                    url = location.IsAbsoluteUri ? location : new Uri(url, location);
                    continue;
                }

                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    throw new CalendarSyncException("The calendar server rejected the username or password. For iCloud, use an app-specific password.", isAuthenticationError: true);
                if (tolerateNotFound && response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
                    return (null, url);
                if (!response.IsSuccessStatusCode)
                    throw new CalendarSyncException($"The calendar server returned an error ({status} {response.ReasonPhrase}).");

                var text = await response.Content.ReadAsStringAsync(ct);
                if (string.IsNullOrWhiteSpace(text)) return (null, url);
                try
                {
                    return (XDocument.Parse(text), url);
                }
                catch (XmlException ex)
                {
                    throw new CalendarSyncException("The calendar server sent a response that couldn't be read.", inner: ex);
                }
            }
        }

        throw new CalendarSyncException("The calendar server redirected too many times.");
    }
}
