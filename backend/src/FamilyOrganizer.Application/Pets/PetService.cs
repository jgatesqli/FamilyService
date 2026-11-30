using FamilyOrganizer.Application.Coins;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Users;
using FamilyOrganizer.Domain.Pets;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Pets;

/// <summary>
/// Adopting pets with coins and looking after them: feeding, watering, playing, cleaning up, moving, calling back a
/// pet that ran away, and releasing one. The pet's owner pays for everything, even when a parent does it.
/// </summary>
[Service]
public class PetService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IHouseholdClock clock,
    CoinService coins,
    AuthService auth,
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
            orderby u.SortOrder, u.Name, p.AdoptedAtUtc
            select p).ToListAsync(ct);
        return new PetsDto(
            pets.Select(p => Describe(p, user)).ToList(),
            PetCatalog.Species.ToDictionary(s => s.Key, s => s.Value.Price),
            PetCatalog.FoodPrice,
            PetCatalog.SpecialFoodPrice,
            PetCatalog.WaterPrice,
            PetCatalog.SpecialFoodXp,
            PetCatalog.WaterXp,
            PetCatalog.PlayXp,
            PetCatalog.ScoopXp,
            PetCatalog.PlaysPerDay,
            PetCatalog.PoopReward,
            PetCatalog.HabitatPrices,
            PetCatalog.SlotPrice,
            PetCatalog.MaxCapacity,
            PetCatalog.Decorations.Select(d => new DecorationItemDto(d.Key, d.Value.Name, d.Value.Price, d.Value.Small)).ToList(),
            PetCatalog.Backgrounds);
    }

    /// <summary>
    /// Buys a pet into a habitat with room. Without a habitat it goes to the owner's first one with room; a member's
    /// first habitat is free and made on the spot.
    /// </summary>
    public async Task<PetDto> AdoptAsync(AdoptPetRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var species = request.Species?.Trim().ToLowerInvariant() ?? "";
        if (!PetCatalog.Species.TryGetValue(species, out var info)) throw new ValidationException("Choose a pet from the store.");
        var skins = PetCatalog.Skins[species];
        var skin = string.IsNullOrWhiteSpace(request.Skin) ? skins[0] : request.Skin.Trim().ToLowerInvariant();
        if (!skins.Contains(skin)) throw new ValidationException("Choose one of the pet's colors.");
        var name = ValidateName(request.Name);

        PetHabitat habitat;
        if (request.HabitatId is { } habitatId)
        {
            habitat = await LoadHabitatAsync(habitatId, user, ct);
            if (await PetsInAsync(habitat.Id, ct) >= habitat.Capacity)
                throw new ConflictException($"{habitat.Name} is full. Make room or pick another habitat.");
        }
        else
        {
            habitat = await RoomyHabitatAsync(user.Id, ct)
                ?? throw new ConflictException("All your habitats are full. Make room or buy a new habitat.");
        }

        var owner = await OwnerAsync(user, habitat.OwnerUserId, ct);
        await ChargeAsync(user, owner, info.Price, $"Adopted {name} the {info.Name}", ct);
        var now = clock.UtcNow;
        var pet = new Pet
        {
            OwnerUserId = owner.Id, HabitatId = habitat.Id, Species = species, Skin = skin, Name = name,
            AdoptedAtUtc = now, LastFedAtUtc = now, LastWateredAtUtc = now,
        };
        db.Set<Pet>().Add(pet);
        var forWhom = owner.Id == user.Id ? "" : $" for {owner.Name}";
        await audit.RecordAsync("pet.adopted", "Pet", pet.Id, $"{user.Name} adopted {name} the {info.Name}{forWhom}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return Describe(pet, user);
    }

    public async Task<PetDto> RenameAsync(Guid id, RenamePetRequest request, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct, allowRanAway: true);
        pet.Name = ValidateName(request.Name);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets);
        return Describe(pet, user);
    }

    /// <summary>Moves a pet to another of the owner's habitats that has room.</summary>
    public async Task<PetDto> MoveAsync(Guid id, MovePetRequest request, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct, allowRanAway: true);
        if (request.HabitatId == pet.HabitatId) return Describe(pet, user);
        var habitat = await db.Set<PetHabitat>().FirstOrDefaultAsync(h => h.Id == request.HabitatId && h.OwnerUserId == pet.OwnerUserId, ct)
            ?? throw new NotFoundException("Habitat not found.");
        if (await PetsInAsync(habitat.Id, ct) >= habitat.Capacity) throw new ConflictException($"{habitat.Name} is full.");
        pet.HabitatId = habitat.Id;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets);
        return Describe(pet, user);
    }

    /// <summary>
    /// Basic food is free and only fills a hungry pet. Special food costs coins and gives XP once a day, whether or
    /// not the pet already ate.
    /// </summary>
    public async Task<PetCareResultDto> FeedAsync(Guid id, FeedPetRequest? request, CancellationToken ct)
    {
        var special = ParseFoodKind(request?.Kind);
        var (user, pet) = await LoadForCareAsync(id, ct);
        if (special ? pet.LastSpecialFoodOn == clock.Today : !CareOf(pet).Hungry)
            throw new ConflictException($"{pet.Name} already had {(special ? "special food" : "food")} today.");
        var owner = await OwnerAsync(user, pet.OwnerUserId, ct);
        var price = special ? PetCatalog.SpecialFoodPrice : PetCatalog.FoodPrice;
        await ChargeAsync(user, owner, price, $"{(special ? "Special food" : "Food")} for {pet.Name}", ct);
        var xp = Feed(pet, special);
        return await SaveCareAsync(user, pet, xp, ct);
    }

    /// <summary>Water once a day; it gives XP.</summary>
    public async Task<PetCareResultDto> WaterAsync(Guid id, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct);
        if (!CareOf(pet).Thirsty) throw new ConflictException($"{pet.Name} already had water today.");
        var owner = await OwnerAsync(user, pet.OwnerUserId, ct);
        await ChargeAsync(user, owner, PetCatalog.WaterPrice, $"Water for {pet.Name}", ct);
        var xp = Water(pet);
        return await SaveCareAsync(user, pet, xp, ct);
    }

    /// <summary>Feeds every pet in a habitat that still needs it; the owner pays once for all of them.</summary>
    public async Task<CareAllResultDto> FeedAllAsync(Guid habitatId, FeedPetRequest? request, CancellationToken ct)
    {
        var special = ParseFoodKind(request?.Kind);
        return await CareAllAsync(habitatId, ct,
            needs: p => special ? p.LastSpecialFoodOn != clock.Today : CareOf(p).Hungry,
            price: special ? PetCatalog.SpecialFoodPrice : PetCatalog.FoodPrice,
            reason: n => $"{(special ? "Special food" : "Food")} for {n} pet{(n == 1 ? "" : "s")}",
            care: p => Feed(p, special),
            nothingToDo: special ? "Everyone already had special food today." : "Everyone already ate today.");
    }

    public Task<CareAllResultDto> WaterAllAsync(Guid habitatId, CancellationToken ct) =>
        CareAllAsync(habitatId, ct,
            needs: p => CareOf(p).Thirsty,
            price: PetCatalog.WaterPrice,
            reason: n => $"Water for {n} pet{(n == 1 ? "" : "s")}",
            care: Water,
            nothingToDo: "Everyone already had water today.");

    /// <summary>
    /// Playing always works (the pet does a trick), but only a few plays a day earn XP, an hour apart, so tapping
    /// over and over gives nothing extra.
    /// </summary>
    public async Task<PetCareResultDto> PlayAsync(Guid id, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct);
        var now = clock.UtcNow;
        var (used, nextXpAt) = PetRules.Plays(clock.Today, pet.PlaysOn, pet.PlaysToday, pet.LastPlayAtUtc, now);
        if (nextXpAt is not { } next || next > now) return new PetCareResultDto(Describe(pet, user), 0);

        (pet.PlaysOn, pet.PlaysToday, pet.LastPlayAtUtc) = (clock.Today, used + 1, now);
        return await SaveCareAsync(user, pet, PetCatalog.PlayXp, ct);
    }

    /// <summary>Cleans up a pile; whoever scoops it (the owner or a parent) earns the coins, and the pet that made it gets XP.</summary>
    public async Task<PetCareResultDto> ScoopAsync(Guid poopId, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var poop = await db.Set<PetPoop>().FirstOrDefaultAsync(p => p.Id == poopId, ct);
        if (poop is null || poop.ScoopedAtUtc is not null) throw new ConflictException("That's already been cleaned up.");
        var pet = await db.Set<Pet>().FirstAsync(p => p.Id == poop.PetId, ct);
        if (!CanCare(user, pet)) throw new ForbiddenException("Only the owner or a parent can clean up after this pet.");

        (poop.ScoopedAtUtc, poop.ScoopedByUserId) = (clock.UtcNow, user.Id);
        coins.EarnForPetCare(user, PetCatalog.PoopReward, $"Cleaned up after {pet.Name}");
        return await SaveCareAsync(user, pet, PetCatalog.ScoopXp, ct);
    }

    /// <summary>Buys a come-back treat for a pet that ran away: it comes home fed, watered and happy, with all its XP.</summary>
    public async Task<PetDto> CallBackAsync(Guid id, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct, allowRanAway: true);
        if (pet.Status != PetStatus.RanAway) throw new ConflictException($"{pet.Name} is already home.");
        var owner = await OwnerAsync(user, pet.OwnerUserId, ct);
        await ChargeAsync(user, owner, PetCatalog.CallBackPrice(pet.Species), $"Come-back treat for {pet.Name}", ct);
        var now = clock.UtcNow;
        (pet.Status, pet.RanAwayAtUtc, pet.LastFedAtUtc, pet.LastWateredAtUtc) = (PetStatus.Active, null, now, now);
        await audit.RecordAsync("pet.called-back", "Pet", pet.Id, $"{user.Name} called {pet.Name} back home", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return Describe(pet, user);
    }

    /// <summary>Lets a pet go for good, after the person releasing it enters their own PIN. No coins come back.</summary>
    public async Task ReleaseAsync(Guid id, ReleasePetRequest request, CancellationToken ct)
    {
        var (user, pet) = await LoadForCareAsync(id, ct, allowRanAway: true);
        // A wrong PIN counts toward the normal lockout.
        await auth.VerifyPinAsync(user.Id, request.Pin, ct);
        var level = PetRules.Level(pet.Xp).Level;
        db.Set<Pet>().Remove(pet);
        await audit.RecordAsync("pet.released", "Pet", pet.Id,
            $"{user.Name} released {pet.Name} the {PetCatalog.Species[pet.Species].Name}, level {level}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets);
    }

    // ---- Shared with PetHabitatService -------------------------------------------------------------

    public static bool CanManage(User? user, Guid ownerId) => user is not null && (user.Id == ownerId || user.IsParent);

    /// <summary>The member whose coins pay: the logged-in user, or (for parents) the member they're acting for.</summary>
    public async Task<User> OwnerAsync(User user, Guid ownerId, CancellationToken ct)
    {
        if (!CanManage(user, ownerId)) throw new ForbiddenException("Only the owner or a parent can do that.");
        return ownerId == user.Id ? user
            : await db.Set<User>().FirstOrDefaultAsync(u => u.Id == ownerId && u.IsActive, ct) ?? throw new NotFoundException("Family member not found.");
    }

    /// <summary>Takes coins from the owner (free things don't clutter the coin history). The caller saves.</summary>
    public Task ChargeAsync(User actor, User owner, int price, string reason, CancellationToken ct) =>
        price > 0 ? coins.SpendAsync(owner, price, reason, ct, actor) : Task.CompletedTask;

    public Task<int> PetsInAsync(Guid habitatId, CancellationToken ct) => db.Set<Pet>().CountAsync(p => p.HabitatId == habitatId, ct);

    public PetDto Describe(Pet p, User? user)
    {
        var care = CareOf(p);
        var level = PetRules.Level(p.Xp);
        var plays = PetRules.Plays(clock.Today, p.PlaysOn, p.PlaysToday, p.LastPlayAtUtc, clock.UtcNow);
        // A family display with nobody logged in shows the buttons; tapping one asks who you are.
        var canCare = CanCare(user, p) || (user is null && currentUser.IsDisplayDevice);
        return new PetDto(p.Id, p.OwnerUserId, p.HabitatId, p.Species, p.Skin, p.Name, p.AdoptedAtUtc, p.LastFedAtUtc, p.LastWateredAtUtc,
            p.Status, p.RanAwayAtUtc, care.Hungry, care.Thirsty, care.Mood, care.DaysNeglected, canCare,
            p.Xp, level.Level, level.LevelXp, level.NextLevelXp, p.LastSpecialFoodOn == clock.Today, plays.Used, plays.NextXpAtUtc,
            PetCatalog.CallBackPrice(p.Species));
    }

    public PetCare CareOf(Pet p) => PetRules.Care(
        clock.Today,
        DateOnly.FromDateTime(clock.ToLocal(p.LastFedAtUtc)),
        DateOnly.FromDateTime(clock.ToLocal(p.LastWateredAtUtc)));

    // ---- Helpers -----------------------------------------------------------------------------------

    private async Task<CareAllResultDto> CareAllAsync(
        Guid habitatId, CancellationToken ct, Func<Pet, bool> needs, int price, Func<int, string> reason, Func<Pet, int> care, string nothingToDo)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var habitat = await LoadHabitatAsync(habitatId, user, ct);
        var pets = (await db.Set<Pet>().Where(p => p.HabitatId == habitat.Id && p.Status == PetStatus.Active).ToListAsync(ct))
            .Where(needs).ToList();
        if (pets.Count == 0) throw new ConflictException(nothingToDo);

        var owner = await OwnerAsync(user, habitat.OwnerUserId, ct);
        var cost = price * pets.Count;
        await ChargeAsync(user, owner, cost, reason(pets.Count), ct);
        var gained = pets.Select(care).ToList();
        for (var i = 0; i < pets.Count; i++) pets[i].Xp += gained[i];
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return new CareAllResultDto(pets.Select((p, i) => new PetCareResultDto(Describe(p, user), gained[i])).ToList(), cost);
    }

    /// <summary>Feeds a pet; returns the XP it earned.</summary>
    private int Feed(Pet pet, bool special)
    {
        pet.LastFedAtUtc = clock.UtcNow;
        if (!special) return 0;
        pet.LastSpecialFoodOn = clock.Today;
        return PetCatalog.SpecialFoodXp;
    }

    private int Water(Pet pet)
    {
        pet.LastWateredAtUtc = clock.UtcNow;
        return PetCatalog.WaterXp;
    }

    private static bool ParseFoodKind(string? kind) => (kind?.Trim().ToLowerInvariant() ?? "basic") switch
    {
        "basic" => false,
        "special" => true,
        _ => throw new ValidationException("Choose basic or special food."),
    };

    private static string ValidateName(string? name)
    {
        name = name?.Trim() ?? "";
        if (name.Length is 0 or > 30) throw new ValidationException("Give your pet a name (up to 30 characters).");
        return name;
    }

    private async Task<PetHabitat> LoadHabitatAsync(Guid id, User user, CancellationToken ct)
    {
        var habitat = await db.Set<PetHabitat>().FirstOrDefaultAsync(h => h.Id == id, ct) ?? throw new NotFoundException("Habitat not found.");
        if (!CanManage(user, habitat.OwnerUserId)) throw new ForbiddenException("Only the owner or a parent can do that.");
        return habitat;
    }

    /// <summary>The member's first habitat with a free slot; their first habitat (free) if they have none yet.</summary>
    private async Task<PetHabitat?> RoomyHabitatAsync(Guid ownerId, CancellationToken ct)
    {
        var habitats = await db.Set<PetHabitat>().Where(h => h.OwnerUserId == ownerId).OrderBy(h => h.SortOrder).ToListAsync(ct);
        if (habitats.Count == 0)
        {
            var home = new PetHabitat { OwnerUserId = ownerId, Name = "Home", CreatedAtUtc = clock.UtcNow };
            db.Set<PetHabitat>().Add(home);
            return home;
        }
        var counts = await db.Set<Pet>().Where(p => p.OwnerUserId == ownerId).GroupBy(p => p.HabitatId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return habitats.FirstOrDefault(h => counts.GetValueOrDefault(h.Id) < h.Capacity);
    }

    private async Task<(User User, Pet Pet)> LoadForCareAsync(Guid id, CancellationToken ct, bool allowRanAway = false)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var pet = await db.Set<Pet>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Pet not found.");
        if (!CanCare(user, pet)) throw new ForbiddenException("Only the owner or a parent can take care of this pet.");
        if (!allowRanAway && pet.Status == PetStatus.RanAway) throw new ConflictException($"{pet.Name} ran away. Call them back first.");
        return (user, pet);
    }

    private async Task<PetCareResultDto> SaveCareAsync(User user, Pet pet, int xp, CancellationToken ct)
    {
        pet.Xp += xp;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Pets, ChangeTopics.Coins);
        return new PetCareResultDto(Describe(pet, user), xp);
    }

    private static bool CanCare(User? user, Pet pet) => CanManage(user, pet.OwnerUserId);
}
