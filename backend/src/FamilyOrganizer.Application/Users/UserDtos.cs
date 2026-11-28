using FamilyOrganizer.Domain.Users;

namespace FamilyOrganizer.Application.Users;

/// <summary>Public info shown on the login screen and used to color calendars/chores.</summary>
public record MemberDto(Guid Id, string Name, string Color, string? Avatar, bool IsParent, bool IsAdmin, int SortOrder)
{
    public static MemberDto From(User u) => new(u.Id, u.Name, u.Color, u.Avatar, u.IsParent, u.IsAdmin, u.SortOrder);
}

/// <summary>Full user details for administrators.</summary>
public record UserDto(
    Guid Id,
    string Name,
    string Color,
    string? Avatar,
    bool IsParent,
    bool IsAdmin,
    bool IsActive,
    int SortOrder,
    string? Username,
    bool HasPassword,
    bool IsLockedOut,
    DateTime CreatedAtUtc)
{
    public static UserDto From(User u) => new(
        u.Id, u.Name, u.Color, u.Avatar, u.IsParent, u.IsAdmin, u.IsActive, u.SortOrder,
        u.Username, u.PasswordHash is not null, u.LockedUntilUtc > DateTime.UtcNow, u.CreatedAtUtc);
}

public record CreateUserRequest(
    string Name,
    string Color,
    string? Avatar,
    string Pin,
    bool IsParent,
    bool IsAdmin,
    string? Username,
    string? Password);

public record UpdateUserRequest(
    string Name,
    string Color,
    string? Avatar,
    bool IsParent,
    bool IsAdmin,
    bool IsActive,
    int SortOrder,
    string? Username);

public record ResetPinRequest(string Pin);

public record SetPasswordRequest(string Password);
