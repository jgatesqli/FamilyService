using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Pets;

/// <summary>A decoration a member bought. It sits in their tray until it's placed in one of their habitats.</summary>
public class PetDecoration : Entity
{
    public Guid OwnerUserId { get; set; }

    /// <summary>What it is ("oak-tree"; see PetCatalog.Decorations).</summary>
    public string ItemId { get; set; } = "";

    /// <summary>The habitat it's placed in, or null while it's in the tray.</summary>
    public Guid? HabitatId { get; set; }

    /// <summary>Position across the habitat, 0-100 %.</summary>
    public double X { get; set; }

    /// <summary>"back" (behind the pets) or "front" (in front of them; small items only).</summary>
    public string Lane { get; set; } = "back";

    public bool Flipped { get; set; }
    public DateTime PurchasedAtUtc { get; set; } = DateTime.UtcNow;
}
