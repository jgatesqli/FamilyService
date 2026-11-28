using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Users;

public class User : Entity
{
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#0d6efd";

    /// <summary>Optional emoji shown on the avatar instead of initials.</summary>
    public string? Avatar { get; set; }

    public string PinHash { get; set; } = "";

    /// <summary>Username + password are only used by admins to unlock admin-only areas.</summary>
    public string? Username { get; set; }
    public string? PasswordHash { get; set; }

    public bool IsAdmin { get; set; }
    public bool IsParent { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public int FailedLoginAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// A browser (e.g. the kitchen touchscreen) trusted to show family data without anyone logged in.
/// </summary>
public class DisplayDevice : Entity
{
    public string Name { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeenAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
