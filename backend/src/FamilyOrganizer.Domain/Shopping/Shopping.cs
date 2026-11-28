using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Shopping;

public enum ShoppingItemSource
{
    Manual,
    Generated,
    Suggestion,
}

public class ShoppingCategory : Entity
{
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}

public class ShoppingItem : Entity
{
    public string Name { get; set; } = "";
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public string? Note { get; set; }
    public Guid? CategoryId { get; set; }
    public ShoppingItemSource Source { get; set; } = ShoppingItemSource.Manual;

    public bool IsPurchased { get; set; }
    public DateTime? PurchasedAtUtc { get; set; }
    public Guid? PurchasedByUserId { get; set; }

    public Guid? AddedByUserId { get; set; }
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Purchase history for an item name, used for replenishment suggestions.</summary>
public class ItemHistory : Entity
{
    /// <summary>Lower-cased, trimmed name used for matching.</summary>
    public string NormalizedName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public Guid? CategoryId { get; set; }
    public DateTime? LastPurchasedAtUtc { get; set; }
    public int PurchaseCount { get; set; }
    public double? AverageIntervalDays { get; set; }

    /// <summary>User-defined replenishment interval; overrides the average when set.</summary>
    public int? ExpectedIntervalDays { get; set; }
    public DateTime? SuggestionDismissedUntilUtc { get; set; }
}
