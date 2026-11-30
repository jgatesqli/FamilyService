using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Pets;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Pets;

/// <summary>
/// Members' habitats: buying more, making room for more pets, picking a background, and decorating them. The owner
/// pays, even when a parent does it for them.
/// </summary>
[Service]
public class PetHabitatService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IHouseholdClock clock,
    PetService pets,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    /// <summary>A member's habitats with their pets, poops and decorations. Anyone in the family can look.</summary>
    public async Task<MemberHabitatsDto> GetAsync(Guid? ownerId, CancellationToken ct)
    {
        var user = await currentUser.GetUserAsync(ct);
        var id = ownerId ?? user?.Id ?? throw new ValidationException("Choose a family member.");
        if (!await db.Set<User>().AnyAsync(u => u.Id == id && u.IsActive, ct)) throw new NotFoundException("Family member not found.");

        var habitats = await db.Set<PetHabitat>().AsNoTracking().Where(h => h.OwnerUserId == id).OrderBy(h => h.SortOrder).ToListAsync(ct);
        var ids = habitats.Select(h => h.Id).ToList();
        var petList = await db.Set<Pet>().AsNoTracking().Where(p => p.OwnerUserId == id).OrderBy(p => p.AdoptedAtUtc).ToListAsync(ct);
        var poops = await db.Set<PetPoop>().AsNoTracking()
            .Where(p => ids.Contains(p.HabitatId) && p.ScoopedAtUtc == null).OrderBy(p => p.AppearedAtUtc).ToListAsync(ct);
        var decorations = await db.Set<PetDecoration>().AsNoTracking().Where(d => d.OwnerUserId == id).OrderBy(d => d.PurchasedAtUtc).ToListAsync(ct);

        var canManage = PetService.CanManage(user, id) || (user is null && currentUser.IsDisplayDevice);
        return new MemberHabitatsDto(
            id,
            canManage,
            habitats.Select(h => new HabitatDto(
                h.Id, h.OwnerUserId, h.Name, h.SortOrder, h.Capacity, h.Background,
                PetCatalog.DecorationSlots(h.Capacity),
                h.Capacity < PetCatalog.MaxCapacity ? PetCatalog.SlotPrice : null,
                petList.Where(p => p.HabitatId == h.Id).Select(p => pets.Describe(p, user)).ToList(),
                poops.Where(p => p.HabitatId == h.Id).Select(p => new PoopDto(p.Id, p.PetId, p.X)).ToList(),
                decorations.Where(d => d.HabitatId == h.Id).Select(ToDto).ToList())).ToList(),
            decorations.Where(d => d.HabitatId is null).Select(ToDto).ToList(),
            NewHabitatPrice(habitats.Count));
    }

    /// <summary>Buys a new habitat (a member's first is free).</summary>
    public async Task<MemberHabitatsDto> CreateAsync(CreateHabitatRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var owner = await pets.OwnerAsync(user, request.OwnerUserId ?? user.Id, ct);
        var name = ValidateName(request.Name);
        var count = await db.Set<PetHabitat>().CountAsync(h => h.OwnerUserId == owner.Id, ct);
        var price = NewHabitatPrice(count) ?? throw new ConflictException($"You can have up to {PetCatalog.MaxHabitats} habitats.");

        await pets.ChargeAsync(user, owner, price, $"New habitat: {name}", ct);
        var habitat = new PetHabitat { OwnerUserId = owner.Id, Name = name, SortOrder = count, CreatedAtUtc = clock.UtcNow };
        db.Set<PetHabitat>().Add(habitat);
        await audit.RecordAsync("pet.habitat-created", "PetHabitat", habitat.Id, $"{user.Name} made a new habitat, {name}, for {owner.Name}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return await GetAsync(owner.Id, ct);
    }

    /// <summary>Renames a habitat or changes its background.</summary>
    public async Task<MemberHabitatsDto> UpdateAsync(Guid id, UpdateHabitatRequest request, CancellationToken ct)
    {
        var (_, habitat) = await LoadAsync(id, ct);
        if (request.Name is not null) habitat.Name = ValidateName(request.Name);
        if (request.Background is not null)
        {
            var background = request.Background.Trim().ToLowerInvariant();
            if (!PetCatalog.Backgrounds.Contains(background)) throw new ValidationException("Choose one of the backgrounds.");
            habitat.Background = background;
        }
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets);
        return await GetAsync(habitat.OwnerUserId, ct);
    }

    /// <summary>Makes room for one more pet (and two more decorations).</summary>
    public async Task<MemberHabitatsDto> ExpandAsync(Guid id, CancellationToken ct)
    {
        var (user, habitat) = await LoadAsync(id, ct);
        if (habitat.Capacity >= PetCatalog.MaxCapacity) throw new ConflictException($"{habitat.Name} is as big as it gets ({PetCatalog.MaxCapacity} pets).");
        var owner = await pets.OwnerAsync(user, habitat.OwnerUserId, ct);
        await pets.ChargeAsync(user, owner, PetCatalog.SlotPrice, $"Made room in {habitat.Name}", ct);
        habitat.Capacity++;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return await GetAsync(habitat.OwnerUserId, ct);
    }

    /// <summary>Buys a decoration; it goes into the owner's tray, ready to place in any of their habitats.</summary>
    public async Task<MemberHabitatsDto> BuyDecorationAsync(BuyDecorationRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var owner = await pets.OwnerAsync(user, request.OwnerUserId ?? user.Id, ct);
        var itemId = request.ItemId?.Trim().ToLowerInvariant() ?? "";
        if (!PetCatalog.Decorations.TryGetValue(itemId, out var item)) throw new ValidationException("Choose a decoration from the store.");
        await pets.ChargeAsync(user, owner, item.Price, $"Decoration: {item.Name}", ct);
        db.Set<PetDecoration>().Add(new PetDecoration { OwnerUserId = owner.Id, ItemId = itemId, PurchasedAtUtc = clock.UtcNow });
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return await GetAsync(owner.Id, ct);
    }

    /// <summary>
    /// Saves customize mode: the decorations listed are placed in this habitat (from the tray or already here); any
    /// that were here and aren't listed go back to the tray.
    /// </summary>
    public async Task<MemberHabitatsDto> SaveLayoutAsync(Guid id, IReadOnlyList<LayoutItem> layout, CancellationToken ct)
    {
        var (_, habitat) = await LoadAsync(id, ct);
        var slots = PetCatalog.DecorationSlots(habitat.Capacity);
        if (layout.Count > slots) throw new ValidationException($"{habitat.Name} has room for {slots} decorations. Make room for more.");
        if (layout.Select(l => l.DecorationId).Distinct().Count() != layout.Count) throw new ValidationException("Each decoration can only be placed once.");

        var owned = await db.Set<PetDecoration>().Where(d => d.OwnerUserId == habitat.OwnerUserId).ToDictionaryAsync(d => d.Id, ct);
        foreach (var d in owned.Values.Where(d => d.HabitatId == habitat.Id)) d.HabitatId = null;
        foreach (var item in layout)
        {
            if (!owned.TryGetValue(item.DecorationId, out var decoration)) throw new NotFoundException("Decoration not found.");
            if (decoration.HabitatId is not null) throw new ConflictException("That decoration is in another habitat. Take it out there first.");
            var lane = item.Lane?.Trim().ToLowerInvariant();
            if (lane is not ("back" or "front")) throw new ValidationException("Choose the back or front for each decoration.");
            if (lane == "front" && !PetCatalog.Decorations[decoration.ItemId].Small) lane = "back";
            (decoration.HabitatId, decoration.X, decoration.Lane, decoration.Flipped) = (habitat.Id, Math.Clamp(item.X, 0, 100), lane, item.Flipped);
        }
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets);
        return await GetAsync(habitat.OwnerUserId, ct);
    }

    private static int? NewHabitatPrice(int count) => count < PetCatalog.MaxHabitats ? PetCatalog.HabitatPrices[count] : null;

    private static DecorationDto ToDto(PetDecoration d) => new(d.Id, d.ItemId, d.HabitatId, d.X, d.Lane, d.Flipped);

    private static string ValidateName(string? name)
    {
        name = name?.Trim() ?? "";
        if (name.Length is 0 or > 30) throw new ValidationException("Give the habitat a name (up to 30 characters).");
        return name;
    }

    private async Task<(User User, PetHabitat Habitat)> LoadAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var habitat = await db.Set<PetHabitat>().FirstOrDefaultAsync(h => h.Id == id, ct) ?? throw new NotFoundException("Habitat not found.");
        if (!PetService.CanManage(user, habitat.OwnerUserId)) throw new ForbiddenException("Only the owner or a parent can change this habitat.");
        return (user, habitat);
    }
}
