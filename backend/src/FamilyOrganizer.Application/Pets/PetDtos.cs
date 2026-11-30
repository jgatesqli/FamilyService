using FamilyOrganizer.Domain.Pets;

namespace FamilyOrganizer.Application.Pets;

public record PetDto(
    Guid Id,
    Guid OwnerUserId,
    Guid HabitatId,
    string Species,
    string Skin,
    string Name,
    DateTime AdoptedAtUtc,
    DateTime LastFedAtUtc,
    DateTime LastWateredAtUtc,
    PetStatus Status,
    DateTime? RanAwayAtUtc,
    bool Hungry,
    bool Thirsty,
    PetMood Mood,
    int DaysNeglected,
    bool CanCare,
    int Xp,
    int Level,
    int LevelXp,
    int? NextLevelXp,
    bool HadSpecialFood,
    int PlaysToday,
    DateTime? NextPlayXpAtUtc,
    int CallBackPrice);

public record DecorationItemDto(string Id, string Name, int Price, bool Small);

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
    int PlaysPerDay,
    int PoopReward,
    IReadOnlyList<int> HabitatPrices,
    int SlotPrice,
    int MaxCapacity,
    IReadOnlyList<DecorationItemDto> Decorations,
    IReadOnlyList<string> Backgrounds);

public record PoopDto(Guid Id, Guid PetId, double X);

public record DecorationDto(Guid Id, string ItemId, Guid? HabitatId, double X, string Lane, bool Flipped);

public record HabitatDto(
    Guid Id,
    Guid OwnerUserId,
    string Name,
    int SortOrder,
    int Capacity,
    string Background,
    int DecorationSlots,
    int? ExpandPrice,
    IReadOnlyList<PetDto> Pets,
    IReadOnlyList<PoopDto> Poops,
    IReadOnlyList<DecorationDto> Decorations);

/// <summary>One member's habitats, plus the decorations in their tray and what the next habitat costs (null at the limit).</summary>
public record MemberHabitatsDto(Guid OwnerUserId, bool CanManage, IReadOnlyList<HabitatDto> Habitats, IReadOnlyList<DecorationDto> Tray, int? NewHabitatPrice);

/// <summary>HabitatId is optional: without one the pet goes to the owner's first habitat with room (a first one is made if needed).</summary>
public record AdoptPetRequest(string Species, string Name, string? Skin = null, Guid? HabitatId = null);

/// <summary>"basic" (free, just fills the pet up) or "special" (costs coins and gives XP).</summary>
public record FeedPetRequest(string? Kind);

public record RenamePetRequest(string Name);

public record MovePetRequest(Guid HabitatId);

public record ReleasePetRequest(string? Pin);

/// <summary>What a care action did: the pet afterwards and the XP it earned (0 for a play past today's limit).</summary>
public record PetCareResultDto(PetDto Pet, int XpGained);

/// <summary>Feed all / water all: each pet that needed it, and the total the owner paid.</summary>
public record CareAllResultDto(IReadOnlyList<PetCareResultDto> Results, int Cost);

/// <summary>OwnerUserId defaults to the logged-in member; parents can buy for anyone (the owner pays).</summary>
public record CreateHabitatRequest(string Name, Guid? OwnerUserId = null);

public record UpdateHabitatRequest(string? Name, string? Background);

public record BuyDecorationRequest(string ItemId, Guid? OwnerUserId = null);

/// <summary>A decoration's place in a habitat (customize mode). Decorations left out go back to the tray.</summary>
public record LayoutItem(Guid DecorationId, double X, string Lane, bool Flipped);
