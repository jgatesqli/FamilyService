using FamilyOrganizer.Domain.Shopping;

namespace FamilyOrganizer.Application.Shopping;

/// <summary>Purchase-history math for replenishment suggestions. Suggestions are reminders only.</summary>
public static class ReplenishmentRules
{
    /// <summary>Default snooze when an item without any known interval is dismissed.</summary>
    public const int DefaultDismissDays = 7;

    /// <summary>The interval used for suggestions: the user's own, else the average once there are 2+ purchases.</summary>
    public static double? IntervalDays(ItemHistory h) =>
        h.ExpectedIntervalDays is > 0 ? h.ExpectedIntervalDays : h.PurchaseCount >= 2 ? h.AverageIntervalDays : null;

    public static bool IsDue(ItemHistory h, DateTime utcNow)
    {
        if (h.LastPurchasedAtUtc is null || IntervalDays(h) is not { } interval) return false;
        if (h.SuggestionDismissedUntilUtc is { } until && until > utcNow) return false;
        return h.LastPurchasedAtUtc.Value.AddDays(interval) <= utcNow;
    }

    /// <summary>
    /// Records a purchase. Purchases less than a day apart (same shopping trip) don't count as a new interval.
    /// </summary>
    public static void RecordPurchase(ItemHistory h, DateTime utcNow)
    {
        if (h.LastPurchasedAtUtc is { } last)
        {
            var days = (utcNow - last).TotalDays;
            if (days < 1) return;
            var intervals = Math.Max(0, h.PurchaseCount - 1);
            h.AverageIntervalDays = h.AverageIntervalDays is { } avg && intervals > 0
                ? (avg * intervals + days) / (intervals + 1)
                : days;
        }
        h.PurchaseCount++;
        h.LastPurchasedAtUtc = utcNow;
        h.SuggestionDismissedUntilUtc = null;
    }

    public static void Dismiss(ItemHistory h, DateTime utcNow) =>
        h.SuggestionDismissedUntilUtc = utcNow.AddDays(IntervalDays(h) ?? DefaultDismissDays);
}
