using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Users;

[Service]
public class AuthService(IAppDbContext db, CredentialHasher hasher, ICurrentUser currentUser, IAuditLog audit)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<MemberDto>> ListMembersAsync(CancellationToken ct) =>
        await db.Set<User>().AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.SortOrder).ThenBy(u => u.Name)
            .Select(u => new MemberDto(u.Id, u.Name, u.Color, u.Avatar, u.IsParent, u.IsAdmin, u.SortOrder))
            .ToListAsync(ct);

    /// <summary>Checks a user's PIN, applying lockout after repeated failures. Returns the user on success.</summary>
    public async Task<User> VerifyPinAsync(Guid userId, string? pin, CancellationToken ct)
    {
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
            ?? throw new ValidationException("Unknown family member.");
        EnsureNotLocked(user);

        if (pin is null || !hasher.Verify(user, user.PinHash, pin))
        {
            await RegisterFailureAsync(user, ct);
            throw new ValidationException(RemainingMessage(user, "PIN"));
        }

        await ResetFailuresAsync(user, ct);
        return user;
    }

    public async Task<User> VerifyPasswordAsync(string? username, string? password, CancellationToken ct)
    {
        var normalized = username?.Trim().ToLowerInvariant();
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Username == normalized && u.IsActive && u.IsAdmin, ct)
            ?? throw new ValidationException("Incorrect username or password.");
        EnsureNotLocked(user);

        if (password is null || user.PasswordHash is null || !hasher.Verify(user, user.PasswordHash, password))
        {
            await RegisterFailureAsync(user, ct);
            throw new ValidationException(RemainingMessage(user, "username or password"));
        }

        await ResetFailuresAsync(user, ct);
        return user;
    }

    /// <summary>
    /// Confirms that the acting user authorized a sensitive action. On a family display the PIN must be
    /// re-entered (sent in the X-Confirm-Pin header); on a personal device the existing session is sufficient.
    /// The client reacts to "PIN_REQUIRED" by prompting for the PIN and retrying the request.
    /// </summary>
    public async Task ConfirmActingUserAsync(User actingUser, CancellationToken ct)
    {
        if (!currentUser.IsDisplayDevice) return;
        var pin = currentUser.ConfirmationPin;
        if (string.IsNullOrEmpty(pin)) throw new AppException(403, "PIN_REQUIRED");
        await VerifyPinAsync(actingUser.Id, pin, ct);
    }

    public async Task ChangeOwnPinAsync(string currentPin, string newPin, CancellationToken ct)
    {
        var me = await currentUser.RequireUserAsync(ct);
        CredentialHasher.ValidatePin(newPin);
        var user = await VerifyPinAsync(me.Id, currentPin, ct);
        user.PinHash = hasher.Hash(user, newPin);
        await audit.RecordAsync("user.pin-changed", "User", user.Id, $"{user.Name} changed their PIN", ct);
        await db.SaveChangesAsync(ct);
    }

    private static void EnsureNotLocked(User user)
    {
        if (user.LockedUntilUtc is { } until && until > DateTime.UtcNow)
        {
            var minutes = Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
            throw new LockedOutException($"Too many attempts. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.");
        }
    }

    private async Task RegisterFailureAsync(User user, CancellationToken ct)
    {
        user.FailedLoginAttempts++;
        if (user.FailedLoginAttempts >= MaxFailedAttempts)
        {
            user.LockedUntilUtc = DateTime.UtcNow.Add(LockoutDuration);
            user.FailedLoginAttempts = 0;
            await audit.RecordAsync("user.locked-out", "User", user.Id, $"{user.Name} was locked out after {MaxFailedAttempts} failed attempts", ct);
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task ResetFailuresAsync(User user, CancellationToken ct)
    {
        if (user.FailedLoginAttempts == 0 && user.LockedUntilUtc is null) return;
        user.FailedLoginAttempts = 0;
        user.LockedUntilUtc = null;
        await db.SaveChangesAsync(ct);
    }

    private static string RemainingMessage(User user, string what)
    {
        if (user.LockedUntilUtc > DateTime.UtcNow) return $"Too many attempts. Try again in {LockoutDuration.TotalMinutes:0} minutes.";
        var left = MaxFailedAttempts - user.FailedLoginAttempts;
        return $"Incorrect {what}. {left} attempt{(left == 1 ? "" : "s")} left.";
    }
}
