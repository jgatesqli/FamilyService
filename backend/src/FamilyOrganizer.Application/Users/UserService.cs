using System.Text.RegularExpressions;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Users;

/// <summary>Administrator user management.</summary>
[Service]
public partial class UserService(
    IAppDbContext db,
    ICurrentUser currentUser,
    CredentialHasher hasher,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var users = await db.Set<User>().AsNoTracking().OrderBy(u => u.SortOrder).ThenBy(u => u.Name).ToListAsync(ct);
        return users.Select(UserDto.From).ToList();
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var user = await BuildUserAsync(request, ct);
        user.SortOrder = await db.Set<User>().CountAsync(ct);
        db.Set<User>().Add(user);
        await audit.RecordAsync("user.created", "User", user.Id, $"Added {user.Name}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Users);
        return UserDto.From(user);
    }

    /// <summary>Validates and builds a new user; shared with the setup wizard.</summary>
    public async Task<User> BuildUserAsync(CreateUserRequest request, CancellationToken ct)
    {
        var name = ValidateName(request.Name);
        CredentialHasher.ValidatePin(request.Pin);

        var user = new User
        {
            Name = name,
            Color = ValidateColor(request.Color),
            Avatar = string.IsNullOrWhiteSpace(request.Avatar) ? null : request.Avatar.Trim(),
            IsParent = request.IsParent || request.IsAdmin,
            IsAdmin = request.IsAdmin,
        };
        user.PinHash = hasher.Hash(user, request.Pin);

        if (request.IsAdmin)
        {
            user.Username = await ValidateUsernameAsync(request.Username, null, ct);
            CredentialHasher.ValidatePassword(request.Password);
            user.PasswordHash = hasher.Hash(user, request.Password!);
        }
        return user;
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        var me = await currentUser.RequireAdminAsync(ct);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User not found.");

        if (user.Id == me.Id && (!request.IsActive || !request.IsAdmin))
            throw new ValidationException("You can't deactivate yourself or remove your own admin access.");

        if (user.IsAdmin && (!request.IsAdmin || !request.IsActive))
        {
            var otherAdmins = await db.Set<User>().CountAsync(u => u.IsAdmin && u.IsActive && u.Id != id, ct);
            if (otherAdmins == 0) throw new ValidationException("There must be at least one active administrator.");
        }

        user.Name = ValidateName(request.Name);
        user.Color = ValidateColor(request.Color);
        user.Avatar = string.IsNullOrWhiteSpace(request.Avatar) ? null : request.Avatar.Trim();
        user.IsAdmin = request.IsAdmin;
        user.IsParent = request.IsParent || request.IsAdmin;
        user.IsActive = request.IsActive;
        user.SortOrder = request.SortOrder;

        if (request.IsAdmin)
        {
            user.Username = await ValidateUsernameAsync(request.Username, user.Id, ct);
            if (user.PasswordHash is null)
                throw new ValidationException("Set a password for this user before making them an administrator.");
        }

        await audit.RecordAsync("user.updated", "User", user.Id, $"Updated {user.Name}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Users);
        return UserDto.From(user);
    }

    public async Task ResetPinAsync(Guid id, string pin, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        CredentialHasher.ValidatePin(pin);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User not found.");
        user.PinHash = hasher.Hash(user, pin);
        user.FailedLoginAttempts = 0;
        user.LockedUntilUtc = null;
        await audit.RecordAsync("user.pin-reset", "User", user.Id, $"Reset PIN for {user.Name}", ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetPasswordAsync(Guid id, string password, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        CredentialHasher.ValidatePassword(password);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User not found.");
        user.PasswordHash = hasher.Hash(user, password);
        await audit.RecordAsync("user.password-set", "User", user.Id, $"Set password for {user.Name}", ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UnlockAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User not found.");
        user.FailedLoginAttempts = 0;
        user.LockedUntilUtc = null;
        await db.SaveChangesAsync(ct);
    }

    private static string ValidateName(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 50) throw new ValidationException("Name is required (max 50 characters).");
        return name;
    }

    public static string ValidateColor(string? color)
    {
        if (color is null || !ColorRegex().IsMatch(color)) throw new ValidationException("Color must be a hex value like #3366ff.");
        return color.ToLowerInvariant();
    }

    private async Task<string> ValidateUsernameAsync(string? username, Guid? existingId, CancellationToken ct)
    {
        var normalized = username?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || normalized.Length < 3 || normalized.Length > 50)
            throw new ValidationException("Administrators need a username (3-50 characters).");
        if (await db.Set<User>().AnyAsync(u => u.Username == normalized && u.Id != existingId, ct))
            throw new ConflictException("That username is already taken.");
        return normalized;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColorRegex();
}
