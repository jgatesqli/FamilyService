using FamilyOrganizer.Application.Coins;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Pets;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Pets;

public record PetDto(
    Guid Id,
    Guid OwnerUserId,
    string Species,
    string Skin,
    string Name,
    DateTime AdoptedAtUtc,
    DateTime LastFedAtUtc,
    DateTime LastWateredAtUtc,
    bool Hungry,
    bool Thirsty,
    PetMood Mood,
    bool CanCare,
    IReadOnlyList<int> Poops,
    DateTime? NextPoopAtUtc);

/// <summary>The family's pets plus the store prices (so the client never shows a price the server won't charge).</summary>
public record PetsDto(IReadOnlyList<PetDto> Pets, IReadOnlyDictionary<string, int> Prices, int FoodPrice, int WaterPrice);

public record AdoptPetRequest(string Species, string Name, string? Skin = null);

/// <summary>Adopting pets with coins, and feeding and watering them.</summary>
[Service]
public class PetService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IHouseholdClock clock,
    CoinService coins,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    public async Task<PetsDto> ListAsync(CancellationToken ct)
    {
        var user = await currentUser.GetUserAsync(ct);
        var pets = await (
            from p in db.Set<Pet>().AsNoTracking()
            join u in db.Set<User>() on p.OwnerUserId equals u.Id
            where u.IsActive
            orderby u.SortOrder, u.Name
            select p).ToListAsync(ct);
        return new PetsDto(
            pets.Select(p => ToDto(p, user)).ToList(),
            PetCatalog.Species.ToDictionary(s => s.Key, s => s.Value.Price),
            PetCatalog.FoodPrice,
            PetCatalog.WaterPrice);
    }

    /// <summary>Buys a pet for the logged-in member, who must not already have one.</summary>
    public async Task<PetDto> AdoptAsync(AdoptPetRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var species = request.Species?.Trim().ToLowerInvariant() ?? "";
        if (!PetCatalog.Species.TryGetValue(species, out var info)) throw new ValidationException("Choose a pet from the store.");
        var skins = PetCatalog.Skins[species];
        var skin = string.IsNullOrWhiteSpace(request.Skin) ? skins[0] : request.Skin.Trim().ToLowerInvariant();
        if (!skins.Contains(skin)) throw new ValidationException("Choose one of the pet's colors.");
        var name = request.Name?.Trim() ?? "";
        if (name.Length is 0 or > 30) throw new ValidationException("Give your pet a name (up to 30 characters).");
        if (await db.Set<Pet>().AnyAsync(p => p.OwnerUserId == user.Id, ct))
            throw new ConflictException("You already have a pet. Each person can have one at a time.");

        await coins.SpendAsync(user, info.Price, $"Adopted {name} the {info.Name}", ct);
        var now = clock.UtcNow;
        var pet = new Pet { OwnerUserId = user.Id, Species = species, Skin = skin, Name = name, AdoptedAtUtc = now, LastFedAtUtc = now, LastWateredAtUtc = now };
        db.Set<Pet>().Add(pet);
        await audit.RecordAsync("pet.adopted", "Pet", pet.Id, $"{user.Name} adopted {name} the {info.Name}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return ToDto(pet, user);
    }

    public Task<PetDto> FeedAsync(Guid id, CancellationToken ct) => CareAsync(id, water: false, ct);

    public Task<PetDto> WaterAsync(Guid id, CancellationToken ct) => CareAsync(id, water: true, ct);

    /// <summary>Cleans up one of today's poops; whoever scoops it (the owner or a parent) earns the coins.</summary>
    public async Task<PetDto> ScoopAsync(Guid id, int index, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var pet = await db.Set<Pet>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Pet not found.");
        if (!CanCare(user, pet)) throw new ForbiddenException("Only the owner or a parent can clean up after this pet.");
        if (!Poops(pet).Visible.Contains(index)) throw new ConflictException("That's already been cleaned up.");

        var today = clock.Today;
        if (pet.PoopsScoopedOn != today) (pet.PoopsScoopedOn, pet.PoopsScooped) = (today, 0);
        pet.PoopsScooped |= 1 << index;
        coins.EarnForPetCare(user, PetCatalog.PoopReward, $"Cleaned up after {pet.Name}");
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return ToDto(pet, user);
    }

    /// <summary>The owner (or a parent) buys today's food or water. Whoever does it pays.</summary>
    private async Task<PetDto> CareAsync(Guid id, bool water, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var pet = await db.Set<Pet>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Pet not found.");
        if (!CanCare(user, pet)) throw new ForbiddenException("Only the owner or a parent can take care of this pet.");

        var care = CareOf(pet);
        if (water ? !care.Thirsty : !care.Hungry)
            throw new ConflictException($"{pet.Name} already had {(water ? "water" : "food")} today.");

        await coins.SpendAsync(user, water ? PetCatalog.WaterPrice : PetCatalog.FoodPrice, $"{(water ? "Water" : "Food")} for {pet.Name}", ct);
        if (water) pet.LastWateredAtUtc = clock.UtcNow;
        else pet.LastFedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return ToDto(pet, user);
    }

    private static bool CanCare(User? user, Pet pet) => user is not null && (user.Id == pet.OwnerUserId || user.IsParent);

    private PetCare CareOf(Pet p) => PetRules.Care(
        clock.Today,
        DateOnly.FromDateTime(clock.ToLocal(p.LastFedAtUtc)),
        DateOnly.FromDateTime(clock.ToLocal(p.LastWateredAtUtc)));

    private (IReadOnlyList<int> Visible, DateTime? NextUtc) Poops(Pet p)
    {
        var now = clock.Now;
        var adopted = clock.ToLocal(p.AdoptedAtUtc);
        var times = PetRules.PoopTimes(p.Id, clock.Today);
        var scooped = p.PoopsScoopedOn == clock.Today ? p.PoopsScooped : 0;
        var next = PetRules.NextPoop(times, now, adopted);
        return (PetRules.VisiblePoops(times, now, adopted, scooped), next is { } n ? clock.ToUtc(n) : null);
    }

    private PetDto ToDto(Pet p, User? user)
    {
        var care = CareOf(p);
        var poops = Poops(p);
        // A family display with nobody logged in shows the buttons; tapping one asks who you are.
        var canCare = CanCare(user, p) || (user is null && currentUser.IsDisplayDevice);
        return new PetDto(p.Id, p.OwnerUserId, p.Species, p.Skin, p.Name, p.AdoptedAtUtc, p.LastFedAtUtc, p.LastWateredAtUtc,
            care.Hungry, care.Thirsty, care.Mood, canCare, poops.Visible, poops.NextUtc);
    }
}
