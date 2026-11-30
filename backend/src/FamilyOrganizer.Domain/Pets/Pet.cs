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

    /// <summary>The household date <see cref="PoopsScooped"/> applies to; poops reset every day.</summary>
    public DateOnly? PoopsScoopedOn { get; set; }

    /// <summary>Bit i is set once that day's poop number i has been scooped.</summary>
    public int PoopsScooped { get; set; }
}
