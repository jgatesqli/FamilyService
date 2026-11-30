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
    DateTime? NextPoopAtUtc,
    int PoopX,
    int Xp,
    int Level,
    int LevelXp,
    int? NextLevelXp,
    bool HadSpecialFood,
    int PlaysToday,
    DateTime? NextPlayXpAtUtc);

/// <summary>The family's pets plus the store prices and care rules (so the client never shows a price the server won't charge).</summary>
public record PetsDto(
    IReadOnlyList<PetDto> Pets,
    IReadOnlyDictionary<string, int> Prices,
    int FoodPrice,
    int SpecialFoodPrice,
    int WaterPrice,
    int SpecialFoodXp,
    int WaterXp,
    int PlayXp,
    int ScoopXp,
    int PlaysPerDay);

public record AdoptPetRequest(string Species, string Name, string? Skin = null);

/// <summary>"basic" (free, just fills the pet up) or "special" (costs coins and gives XP).</summary>
public record FeedPetRequest(string? Kind);

/// <summary>What a care action did: the pet afterwards and the XP it earned (0 for a play past today's limit).</summary>
public record PetCareResultDto(PetDto Pet, int XpGained);

/// <summary>Adopting pets with coins, and feeding, watering and playing with them.</summary>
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
            PetCatalog.SpecialFoodPrice,
            PetCatalog.WaterPrice,
            PetCatalog.SpecialFoodXp,
            PetCatalog.WaterXp,
            PetCatalog.PlayXp,
            PetCatalog.ScoopXp,
            PetCatalog.PlaysPerDay);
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

    /// <summary>
    /// Basic food is free and only fills a hungry pet. Special food costs coins and gives XP once a day, whether or
    /// not the pet already ate. The pet's owner pays, even when a parent does the feeding.
    /// </summary>
    public async Task<PetCareResultDto> FeedAsync(Guid id, FeedPetRequest? request, CancellationToken ct)
    {
        var special = (request?.Kind?.Trim().ToLowerInvariant() ?? "basic") switch
        {
            "basic" => false,
            "special" => true,
            _ => throw new ValidationException("Choose basic or special food."),
        };
        var (user, pet) = await LoadForCareAsync(id, ct);
        var today = clock.Today;
        if (special)
        {
            if (pet.LastSpecialFoodOn == today) throw new ConflictException($"{pet.Name} already had special food today.");
            await SpendAsync(user, pet, PetCatalog.SpecialFoodPrice, $"Special food for {pet.Name}", ct);
            pet.LastSpecialFoodOn = today;
        }
        else
        {
            if (!CareOf(pet).Hungry) throw new ConflictException($"{pet.Name} already had food today.");
            await SpendAsync(user, pet, PetCatalog.FoodPrice, $"Food for {pet.Name}", ct);
        }
        pet.LastFedAtUtc = clock.UtcNow;
        var xp = special ? PetCatalog.SpecialFoodXp : 0;
        return await SaveCareAsync(user, pet, xp, ct);
    }

    /// <summary>Water once a day; it gives XP.</summary>
    public async Task<PetCareResultDto> WaterAsync(Guid id, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct);
        if (!CareOf(pet).Thirsty) throw new ConflictException($"{pet.Name} already had water today.");
        await SpendAsync(user, pet, PetCatalog.WaterPrice, $"Water for {pet.Name}", ct);
        pet.LastWateredAtUtc = clock.UtcNow;
        return await SaveCareAsync(user, pet, PetCatalog.WaterXp, ct);
    }

    /// <summary>
    /// Playing always works (the pet does a trick), but only a few plays a day earn XP, an hour apart, so tapping
    /// over and over gives nothing extra.
    /// </summary>
    public async Task<PetCareResultDto> PlayAsync(Guid id, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct);
        var now = clock.UtcNow;
        var (used, nextXpAt) = PetRules.Plays(clock.Today, pet.PlaysOn, pet.PlaysToday, pet.LastPlayAtUtc, now);
        if (nextXpAt is not { } next || next > now) return new PetCareResultDto(ToDto(pet, user), 0);

        (pet.PlaysOn, pet.PlaysToday, pet.LastPlayAtUtc) = (clock.Today, used + 1, now);
        return await SaveCareAsync(user, pet, PetCatalog.PlayXp, ct);
    }

    /// <summary>Cleans up today's poop; whoever scoops it (the owner or a parent) earns the coins, and the pet gets XP.</summary>
    public async Task<PetCareResultDto> ScoopAsync(Guid id, int index, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var pet = await db.Set<Pet>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Pet not found.");
        if (!CanCare(user, pet)) throw new ForbiddenException("Only the owner or a parent can clean up after this pet.");
        if (!Poops(pet).Visible.Contains(index)) throw new ConflictException("That's already been cleaned up.");

        var today = clock.Today;
        if (pet.PoopsScoopedOn != today) (pet.PoopsScoopedOn, pet.PoopsScooped) = (today, 0);
        pet.PoopsScooped |= 1 << index;
        coins.EarnForPetCare(user, PetCatalog.PoopReward, $"Cleaned up after {pet.Name}");
        return await SaveCareAsync(user, pet, PetCatalog.ScoopXp, ct);
    }

    private async Task<(User User, Pet Pet)> LoadForCareAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var pet = await db.Set<Pet>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Pet not found.");
        if (!CanCare(user, pet)) throw new ForbiddenException("Only the owner or a parent can take care of this pet.");
        return (user, pet);
    }

    /// <summary>The pet's owner pays for its care, whoever does it. Free care (basic food, water) doesn't clutter the coin history.</summary>
    private async Task SpendAsync(User user, Pet pet, int price, string reason, CancellationToken ct)
    {
        if (price <= 0) return;
        var owner = user.Id == pet.OwnerUserId ? user : await db.Set<User>().FirstAsync(u => u.Id == pet.OwnerUserId, ct);
        await coins.SpendAsync(owner, price, reason, ct, actor: user);
    }

    private async Task<PetCareResultDto> SaveCareAsync(User user, Pet pet, int xp, CancellationToken ct)
    {
        pet.Xp += xp;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return new PetCareResultDto(ToDto(pet, user), xp);
    }

    private static bool CanCare(User? user, Pet pet) => user is not null && (user.Id == pet.OwnerUserId || user.IsParent);

    private PetCare CareOf(Pet p) => PetRules.Care(
        clock.Today,
        DateOnly.FromDateTime(clock.ToLocal(p.LastFedAtUtc)),
        DateOnly.FromDateTime(clock.ToLocal(p.LastWateredAtUtc)));

    private (IReadOnlyList<int> Visible, DateTime? NextUtc, int X) Poops(Pet p)
    {
        var now = clock.Now;
        var adopted = clock.ToLocal(p.AdoptedAtUtc);
        var poop = PetRules.Poop(p.Id, clock.Today);
        TimeOnly[] times = [poop.Time];
        var scooped = p.PoopsScoopedOn == clock.Today ? p.PoopsScooped : 0;
        var next = PetRules.NextPoop(times, now, adopted);
        return (PetRules.VisiblePoops(times, now, adopted, scooped), next is { } n ? clock.ToUtc(n) : null, poop.X);
    }

    private PetDto ToDto(Pet p, User? user)
    {
        var care = CareOf(p);
        var poops = Poops(p);
        var level = PetRules.Level(p.Xp);
        var plays = PetRules.Plays(clock.Today, p.PlaysOn, p.PlaysToday, p.LastPlayAtUtc, clock.UtcNow);
        // A family display with nobody logged in shows the buttons; tapping one asks who you are.
        var canCare = CanCare(user, p) || (user is null && currentUser.IsDisplayDevice);
        return new PetDto(p.Id, p.OwnerUserId, p.Species, p.Skin, p.Name, p.AdoptedAtUtc, p.LastFedAtUtc, p.LastWateredAtUtc,
            care.Hungry, care.Thirsty, care.Mood, canCare, poops.Visible, poops.NextUtc, poops.X,
            p.Xp, level.Level, level.LevelXp, level.NextLevelXp, p.LastSpecialFoodOn == clock.Today, plays.Used, plays.NextXpAtUtc);
    }
}
