using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Pets;

/// <summary>A pile a pet left in its habitat. Each pet poops once a day; piles stay until someone scoops them.</summary>
public class PetPoop : Entity
{
    public Guid HabitatId { get; set; }
    public Guid PetId { get; set; }

    /// <summary>The household date it appeared (one per pet per day).</summary>
    public DateOnly Date { get; set; }

    /// <summary>Position across the habitat, 0-100 %.</summary>
    public double X { get; set; }

    public DateTime AppearedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ScoopedAtUtc { get; set; }
    public Guid? ScoopedByUserId { get; set; }
}
