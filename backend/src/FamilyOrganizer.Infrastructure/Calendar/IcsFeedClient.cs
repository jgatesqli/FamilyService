using FamilyOrganizer.Application.Calendar;
using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Infrastructure.Calendar;

/// <summary>Downloads ICS subscription feeds (Google "secret address", Outlook, school calendars, ...).</summary>
[Service]
public class IcsFeedClient(IHttpClientFactory httpClientFactory) : IIcsFeedClient
{
    private const int MaxBytes = 20 * 1024 * 1024;

    public async Task<string> FetchAsync(string url, CancellationToken ct)
    {
        if (url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[9..];
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(60);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FamilyOrganizer/1.0");

        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
                throw new CalendarSyncException($"The calendar address returned an error ({(int)response.StatusCode} {response.ReasonPhrase}).",
                    (int)response.StatusCode is 401 or 403);
            if (response.Content.Headers.ContentLength > MaxBytes)
                throw new CalendarSyncException("The calendar feed is too large.");

            var text = await response.Content.ReadAsStringAsync(ct);
            if (!text.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
                throw new CalendarSyncException("The address didn't return an iCalendar (.ics) feed.");
            return text;
        }
        catch (HttpRequestException ex)
        {
            throw new CalendarSyncException($"Couldn't reach {new Uri(url).Host}. Check the internet connection.", inner: ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new CalendarSyncException("The calendar address didn't respond in time.", inner: ex);
        }
    }
}
