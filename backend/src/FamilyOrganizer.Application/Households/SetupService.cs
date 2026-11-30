using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Users;
using FamilyOrganizer.Domain.Households;
using FamilyOrganizer.Domain.Shopping;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Households;

/// <summary>Another family member. IsAdmin (with Username + Password) makes them a second administrator, e.g. a spouse.</summary>
public record SetupMemberRequest(string Name, string Color, string? Avatar, string Pin, bool IsParent, bool IsAdmin = false, string? Username = null, string? Password = null);

public record SetupRequest(HouseholdDto Household, CreateUserRequest Admin, IReadOnlyList<SetupMemberRequest>? Members);

/// <summary>First-run wizard: creates the household, the first administrator and any other family members.</summary>
[Service]
public class SetupService(IAppDbContext db, UserService users, HouseholdCache cache)
{
    public static readonly string[] DefaultShoppingCategories =
        ["Produce", "Dairy & Eggs", "Meat & Seafood", "Bakery", "Pantry", "Frozen", "Beverages", "Household", "Personal Care", "Other"];

    public async Task<bool> IsSetupRequiredAsync(CancellationToken ct) =>
        !await db.Set<Household>().AnyAsync(h => h.SetupCompletedAtUtc != null, ct);

    public async Task<User> CompleteSetupAsync(SetupRequest request, CancellationToken ct)
    {
        if (!await IsSetupRequiredAsync(ct)) throw new ConflictException("Setup has already been completed.");
        if (request.Household is null || request.Admin is null) throw new ValidationException("Household and administrator details are required.");

        var household = new Household();
        HouseholdService.Apply(household, request.Household);
        household.SetupCompletedAtUtc = DateTime.UtcNow;
        db.Set<Household>().Add(household);

        var admin = await users.BuildUserAsync(request.Admin with { IsAdmin = true, IsParent = true }, ct);
        db.Set<User>().Add(admin);

        // Usernames are only checked against the database, which is still empty; catch duplicates within this request.
        var usernames = new HashSet<string> { admin.Username! };
        var order = 1;
        foreach (var m in request.Members ?? [])
        {
            var member = await users.BuildUserAsync(
                new CreateUserRequest(m.Name, m.Color, m.Avatar, m.Pin, m.IsParent, m.IsAdmin, m.IsAdmin ? m.Username : null, m.IsAdmin ? m.Password : null), ct);
            if (member.Username is { } username && !usernames.Add(username))
                throw new ConflictException($"The username \"{username}\" is used more than once. Each administrator needs their own.");
            member.SortOrder = order++;
            db.Set<User>().Add(member);
        }

        var categoryOrder = 0;
        foreach (var name in DefaultShoppingCategories)
            db.Set<ShoppingCategory>().Add(new ShoppingCategory { Name = name, SortOrder = categoryOrder++ });

        db.Set<Domain.Audit.AuditEntry>().Add(new Domain.Audit.AuditEntry
        {
            Action = "household.setup",
            EntityType = "Household",
            EntityId = household.Id,
            UserId = admin.Id,
            UserName = admin.Name,
            Summary = $"Set up household \"{household.Name}\"",
        });

        await db.SaveChangesAsync(ct);
        cache.Invalidate();
        return admin;
    }
}
