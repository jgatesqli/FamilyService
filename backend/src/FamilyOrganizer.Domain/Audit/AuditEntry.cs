using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Audit;

public class AuditEntry : Entity
{
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public Guid? UserId { get; set; }

    /// <summary>Snapshot of the actor's name so history survives user changes.</summary>
    public string? UserName { get; set; }

    /// <summary>Dotted action name, e.g. "chore.verified".</summary>
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string Summary { get; set; } = "";
}
