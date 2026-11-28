using FamilyOrganizer.Domain.Shopping;

namespace FamilyOrganizer.Application.Shopping;

public record ShoppingCategoryDto(Guid Id, string Name, int SortOrder);

public record SaveCategoryRequest(string Name, int? SortOrder);

public record ReorderCategoriesRequest(IReadOnlyList<Guid> Ids);

public record ShoppingItemDto(
    Guid Id,
    string Name,
    decimal? Quantity,
    string? Unit,
    string? Note,
    Guid? CategoryId,
    ShoppingItemSource Source,
    bool IsPurchased,
    DateTime? PurchasedAtUtc,
    Guid? PurchasedByUserId,
    Guid? AddedByUserId,
    DateTime AddedAtUtc)
{
    public static ShoppingItemDto From(ShoppingItem i) => new(
        i.Id, i.Name, i.Quantity, i.Unit, i.Note, i.CategoryId, i.Source, i.IsPurchased,
        i.PurchasedAtUtc, i.PurchasedByUserId, i.AddedByUserId, i.AddedAtUtc);
}

/// <summary>Add or edit an item. When CategoryId is null on add, the category is picked automatically.</summary>
public record SaveItemRequest(string Name, decimal? Quantity, string? Unit, string? Note, Guid? CategoryId);

public record BulkAddRequest(IReadOnlyList<SaveItemRequest> Items, ShoppingItemSource? Source);

public record GenerateRequest(DateOnly From, DateOnly To);

/// <summary>A consolidated ingredient proposed for the list; nothing is saved until the user confirms.</summary>
public record GeneratedItemDto(
    string Name,
    decimal? Quantity,
    string? Unit,
    Guid? CategoryId,
    IReadOnlyList<string> Sources,
    bool AlreadyOnList);

public record SuggestionDto(
    Guid HistoryId,
    string Name,
    Guid? CategoryId,
    DateTime? LastPurchasedAtUtc,
    double IntervalDays,
    int DaysSinceLastPurchase,
    bool IsCustomInterval);

public record ItemHistoryDto(
    Guid Id,
    string Name,
    Guid? CategoryId,
    DateTime? LastPurchasedAtUtc,
    int PurchaseCount,
    double? AverageIntervalDays,
    int? ExpectedIntervalDays);

public record UpdateHistoryRequest(int? ExpectedIntervalDays);

public record ShoppingSummaryDto(int OpenCount, int SuggestionCount, IReadOnlyList<SuggestionDto> TopSuggestions);
