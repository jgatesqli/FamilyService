using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Pets;

public enum PetStatus
{
    Active,

    /// <summary>Neglected too long. It keeps its slot, name and XP and can be called back with a come-back treat.</summary>
    RanAway,
}

/// <summary>A family member's virtual pet, bought with coins. It lives in one of the owner's habitats.</summary>
public class Pet : Entity
{
    public Guid OwnerUserId { get; set; }
    public Guid HabitatId { get; set; }
    public PetStatus Status { get; set; }
    public DateTime? RanAwayAtUtc { get; set; }

    /// <summary>cat, dog, monkey, ... (see PetCatalog).</summary>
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
}
