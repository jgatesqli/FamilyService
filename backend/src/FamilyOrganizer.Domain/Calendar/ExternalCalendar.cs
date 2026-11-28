using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Calendar;

public enum ExternalAccountType
{
    AppleCalDav,
    IcsUrl,
}

/// <summary>
/// A connection to an external calendar provider. An ICS subscription has a single calendar.
/// </summary>
public class ExternalCalendarAccount : Entity
{
    public ExternalAccountType Type { get; set; }
    public string Name { get; set; } = "";

    /// <summary>CalDAV server root (Apple: https://caldav.icloud.com) or the ICS URL.</summary>
    public string ServerUrl { get; set; } = "";
    public string? Username { get; set; }

    /// <summary>Password / app-specific password, encrypted with ASP.NET Core Data Protection.</summary>
    public string? EncryptedSecret { get; set; }

    public bool Enabled { get; set; } = true;
    public DateTime? LastSyncAtUtc { get; set; }
    public DateTime? LastSuccessAtUtc { get; set; }
    public string? LastError { get; set; }

    public List<ExternalCalendar> Calendars { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ExternalCalendar : Entity
{
    public Guid AccountId { get; set; }
    public ExternalCalendarAccount? Account { get; set; }

    /// <summary>CalDAV collection URL or ICS URL.</summary>
    public string RemoteUrl { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? RemoteColor { get; set; }

    /// <summary>Whether events from this calendar are imported.</summary>
    public bool Enabled { get; set; }

    /// <summary>The family member this calendar belongs to; null means the whole family.</summary>
    public Guid? OwnerUserId { get; set; }

    public string? SyncToken { get; set; }
    public DateTime? LastSyncAtUtc { get; set; }
    public string? LastError { get; set; }
}
