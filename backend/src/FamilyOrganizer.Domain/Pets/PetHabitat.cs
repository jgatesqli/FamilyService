using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Pets;

/// <summary>A place a member's pets live ("Backyard", "Dragon Cave"). Each member has up to 5, each with room for 1-10 pets.</summary>
public class PetHabitat : Entity
{
    public Guid OwnerUserId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }

    /// <summary>How many pets fit (ran-away pets keep their slot).</summary>
    public int Capacity { get; set; } = 1;

    /// <summary>"auto" (live weather and season) or a fixed theme (see PetCatalog.Backgrounds).</summary>
    public string Background { get; set; } = "auto";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
