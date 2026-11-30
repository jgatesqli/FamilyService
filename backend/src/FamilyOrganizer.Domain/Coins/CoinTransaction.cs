using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Coins;

public enum CoinTransactionKind
{
    /// <summary>Earned when a chore with a coin reward is verified.</summary>
    ChoreReward,

    /// <summary>Added or removed by an administrator.</summary>
    Adjustment,

    /// <summary>Spent in the pet store.</summary>
    Purchase,

    /// <summary>Earned looking after a pet (cleaning up after it).</summary>
    PetCare,
}

/// <summary>
/// One change to a family member's coin balance. The balance is the sum of a member's transactions,
/// so the ledger is the history and the source of truth at once.
/// </summary>
public class CoinTransaction : Entity
{
    public Guid UserId { get; set; }

    /// <summary>Positive when coins are added, negative when they are removed or spent.</summary>
    public int Amount { get; set; }

    public CoinTransactionKind Kind { get; set; }
    public string Reason { get; set; } = "";

    /// <summary>The chore that earned the coins (chore rewards only; at most one reward per chore).</summary>
    public Guid? ChoreId { get; set; }

    /// <summary>Who caused the change (the verifying parent, or the admin making an adjustment).</summary>
    public Guid? ActorUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
