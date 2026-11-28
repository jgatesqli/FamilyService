using FamilyOrganizer.Domain.Calendar;

namespace FamilyOrganizer.Application.Calendar;

public record RemoteCalendarInfo(string Url, string DisplayName, string? Color);

/// <summary>Minimal CalDAV client (implemented in Infrastructure).</summary>
public interface ICalDavClient
{
    Task<IReadOnlyList<RemoteCalendarInfo>> DiscoverCalendarsAsync(string serverUrl, string username, string password, CancellationToken ct);

    /// <summary>Returns the iCalendar text of every event object overlapping the UTC range.</summary>
    Task<IReadOnlyList<string>> FetchEventsAsync(string calendarUrl, string username, string password, DateTime fromUtc, DateTime toUtc, CancellationToken ct);
}

/// <summary>Downloads an ICS subscription feed.</summary>
public interface IIcsFeedClient
{
    Task<string> FetchAsync(string url, CancellationToken ct);
}

/// <summary>A sync failure with a message that is safe and useful to show to the administrator.</summary>
public class CalendarSyncException(string message, bool isAuthenticationError = false, Exception? inner = null) : Exception(message, inner)
{
    public bool IsAuthenticationError { get; } = isAuthenticationError;
}

public record ExternalCalendarDto(
    Guid Id,
    string DisplayName,
    string? RemoteColor,
    bool Enabled,
    Guid? OwnerUserId,
    DateTime? LastSyncAtUtc,
    string? LastError,
    int EventCount);

public record ExternalAccountDto(
    Guid Id,
    ExternalAccountType Type,
    string Name,
    string ServerUrl,
    string? Username,
    bool HasPassword,
    bool Enabled,
    DateTime? LastSyncAtUtc,
    DateTime? LastSuccessAtUtc,
    string? LastError,
    IReadOnlyList<ExternalCalendarDto> Calendars);

public record CreateExternalAccountRequest(
    ExternalAccountType Type,
    string Name,
    string? ServerUrl,
    string? Username,
    string? Password,
    Guid? OwnerUserId);

public record UpdateExternalAccountRequest(string Name, bool Enabled, string? Username, string? Password);

public record UpdateExternalCalendarRequest(bool Enabled, Guid? OwnerUserId);
