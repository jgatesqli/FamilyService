using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Watch;

/// <summary>
/// The Jellyfin server behind the Watch app, which the app set up itself. There is at most one row. Credentials are
/// encrypted with the app's Data Protection keys.
/// </summary>
public class WatchServer : Entity
{
    public string AdminUserName { get; set; } = "";
    public string AdminPasswordProtected { get; set; } = "";
    public string ApiKeyProtected { get; set; } = "";
    public DateTime SetupCompletedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>M3U playlists of free live channels, each added to Jellyfin as a tuner.</summary>
    public List<string> ChannelPlaylists { get; set; } = [];
}

/// <summary>
/// A family member's hidden Jellyfin user, so everyone has their own watch history and limits. UserId null is the
/// shared "Family" profile used on family displays when nobody is logged in.
/// </summary>
public class WatchProfile : Entity
{
    public Guid? UserId { get; set; }
    public string JellyfinUserId { get; set; } = "";
    public string JellyfinUserName { get; set; } = "";
    public string PasswordProtected { get; set; } = "";
    public string? AccessTokenProtected { get; set; }

    /// <summary>Highest allowed Jellyfin rating score (10 = PG / TV-PG, 13 = PG-13, ...); null = no limit.</summary>
    public int? MaxRatingScore { get; set; }
    public bool AllowLiveTv { get; set; } = true;

    /// <summary>Internet radio in the Music app (stations aren't rated, so it's on or off).</summary>
    public bool AllowRadio { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public enum MediaDownloadStatus
{
    Queued,
    Downloading,
    Done,
    Failed,
    Cancelled,
}

public enum MediaDownloadKind
{
    Movie,
    Music,
}

/// <summary>
/// A free film or album being copied from the Internet Archive into the Movies or Music library. Movies are one
/// file; albums and concerts are one file per track.
/// </summary>
public class MediaDownload : Entity
{
    public MediaDownloadKind Kind { get; set; }
    public string Identifier { get; set; } = "";
    public string Title { get; set; } = "";

    /// <summary>Music: the artist (folder name in the Music library).</summary>
    public string? Artist { get; set; }
    public int? Year { get; set; }
    public List<string> FileNames { get; set; } = [];

    /// <summary>The finished file (movies) or folder (albums), relative to the media folder.</summary>
    public string? RelativePath { get; set; }
    public long? SizeBytes { get; set; }
    public long DownloadedBytes { get; set; }
    public MediaDownloadStatus Status { get; set; }
    public string? Error { get; set; }
    public string? LicenseUrl { get; set; }
    public Guid RequestedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}
