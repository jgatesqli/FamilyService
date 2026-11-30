using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Pets;

/// <summary>A family member's virtual pet, bought with coins. Each member has at most one.</summary>
public class Pet : Entity
{
    public Guid OwnerUserId { get; set; }

    /// <summary>cat, dog, monkey, fuzzling, dragon or truck (see PetCatalog).</summary>
    public string Species { get; set; } = "";

    /// <summary>Which color combo of the species (see PetCatalog.Skins).</summary>
    public string Skin { get; set; } = "";

    public string Name { get; set; } = "";
    public DateTime AdoptedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastFedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastWateredAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Total XP from care; the level is worked out from it (see PetRules.Level).</summary>
    public int Xp { get; set; }

    /// <summary>The household date the pet last had special food (once a day).</summary>
    public DateOnly? LastSpecialFoodOn { get; set; }

    /// <summary>The household date <see cref="PlaysToday"/> applies to.</summary>
    public DateOnly? PlaysOn { get; set; }

    /// <summary>Plays that earned XP on <see cref="PlaysOn"/>.</summary>
    public int PlaysToday { get; set; }

    /// <summary>When the pet last earned XP from a play; the next one has to wait PetCatalog.PlayGap.</summary>
    public DateTime? LastPlayAtUtc { get; set; }

    /// <summary>The household date <see cref="PoopsScooped"/> applies to; poops reset every day.</summary>
    public DateOnly? PoopsScoopedOn { get; set; }

    /// <summary>Bit i is set once that day's poop number i has been scooped.</summary>
    public int PoopsScooped { get; set; }
}
