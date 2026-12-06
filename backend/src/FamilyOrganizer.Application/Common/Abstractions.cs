using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Common;

/// <summary>The EF Core context, exposed to the application layer without depending on Infrastructure.</summary>
public interface IAppDbContext
{
    DbSet<TEntity> Set<TEntity>() where TEntity : class;
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Who is making the current request.</summary>
public interface ICurrentUser
{
    /// <summary>The logged-in family member, or null when only a family display (or nobody) is authenticated.</summary>
    Guid? UserId { get; }

    /// <summary>True when the request comes from a browser registered as a family display (kiosk).</summary>
    bool IsDisplayDevice { get; }

    /// <summary>True when the user signed in with username + password (required for admin-only areas).</summary>
    bool IsPasswordSession { get; }

    /// <summary>PIN re-entered by the user to confirm a sensitive action on a family display (X-Confirm-Pin header).</summary>
    string? ConfirmationPin { get; }

    /// <summary>The logged-in user loaded from the database (cached per request); null if not logged in or deactivated.</summary>
    Task<User?> GetUserAsync(CancellationToken ct = default);
}

/// <summary>The household's time zone and "now" in household wall-clock time.</summary>
public interface IHouseholdClock
{
    TimeZoneInfo Zone { get; }
    DateTime UtcNow { get; }

    /// <summary>Current wall-clock time in the household time zone (DateTimeKind.Unspecified).</summary>
    DateTime Now { get; }
    DateOnly Today { get; }
    DateTime ToLocal(DateTime utc);
    DateTime ToUtc(DateTime local);
}

/// <summary>Pushes "something changed" notifications to connected clients (SignalR).</summary>
public interface IChangeNotifier
{
    Task NotifyAsync(params string[] topics);
}

/// <summary>Records important actions. Entries are added to the context and saved with the caller's SaveChanges.</summary>
public interface IAuditLog
{
    Task RecordAsync(string action, string entityType, Guid? entityId, string summary, CancellationToken ct = default);
}

/// <summary>Encrypts integration credentials at rest.</summary>
public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedText);
}

/// <summary>SignalR topics clients subscribe to; each maps to a feature area.</summary>
public static class ChangeTopics
{
    public const string Calendar = "calendar";
    public const string Chores = "chores";
    public const string Coins = "coins";
    public const string Pets = "pets";
    public const string Meals = "meals";
    public const string Recipes = "recipes";
    public const string Shopping = "shopping";
    public const string Photos = "photos";
    public const string Household = "household";
    public const string Users = "users";
    public const string Weather = "weather";
    public const string Watch = "watch";
    public const string Music = "music";
}
