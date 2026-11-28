using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Meals;
using FamilyOrganizer.Domain.Recipes;
using FamilyOrganizer.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Shopping;

/// <summary>
/// The shared shopping list. Any logged-in family member (kids included) can add, edit and check off items;
/// categories and replenishment intervals are managed by parents.
/// </summary>
[Service]
public class ShoppingService(IAppDbContext db, ICurrentUser currentUser, IAuditLog audit, IChangeNotifier notifier)
{
    /// <summary>Purchased items stay visible (in the "Purchased" section) for this many days.</summary>
    public const int PurchasedVisibleDays = 7;

    // ---- Categories ---------------------------------------------------------------

    public async Task<IReadOnlyList<ShoppingCategoryDto>> CategoriesAsync(CancellationToken ct) =>
        await db.Set<ShoppingCategory>().AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new ShoppingCategoryDto(c.Id, c.Name, c.SortOrder))
            .ToListAsync(ct);

    public async Task<ShoppingCategoryDto> CreateCategoryAsync(SaveCategoryRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var name = await ValidateCategoryNameAsync(request.Name, null, ct);
        var order = request.SortOrder ?? (await db.Set<ShoppingCategory>().MaxAsync(c => (int?)c.SortOrder, ct) ?? -1) + 1;
        var category = new ShoppingCategory { Name = name, SortOrder = order };
        db.Set<ShoppingCategory>().Add(category);
        await audit.RecordAsync("shopping.category-created", "ShoppingCategory", category.Id, $"Added shopping category \"{name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return new ShoppingCategoryDto(category.Id, category.Name, category.SortOrder);
    }

    public async Task<ShoppingCategoryDto> UpdateCategoryAsync(Guid id, SaveCategoryRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var category = await db.Set<ShoppingCategory>().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Category not found.");
        category.Name = await ValidateCategoryNameAsync(request.Name, id, ct);
        if (request.SortOrder is { } order) category.SortOrder = order;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return new ShoppingCategoryDto(category.Id, category.Name, category.SortOrder);
    }

    public async Task ReorderCategoriesAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var categories = await db.Set<ShoppingCategory>().ToListAsync(ct);
        for (var i = 0; i < ids.Count; i++)
            if (categories.FirstOrDefault(c => c.Id == ids[i]) is { } c) c.SortOrder = i;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
    }

    /// <summary>Items in a deleted category become uncategorized (FK is SET NULL).</summary>
    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var category = await db.Set<ShoppingCategory>().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Category not found.");
        db.Set<ShoppingCategory>().Remove(category);
        await audit.RecordAsync("shopping.category-deleted", "ShoppingCategory", category.Id, $"Removed shopping category \"{category.Name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
    }

    private async Task<string> ValidateCategoryNameAsync(string? name, Guid? existingId, CancellationToken ct)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 50) throw new ValidationException("Category name is required (max 50 characters).");
        var lower = name.ToLower();
        if (await db.Set<ShoppingCategory>().AnyAsync(c => c.Name.ToLower() == lower && c.Id != existingId, ct))
            throw new ConflictException("That category already exists.");
        return name;
    }

    // ---- Items ------------------------------------------------------------------

    public async Task<IReadOnlyList<ShoppingItemDto>> ListAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-PurchasedVisibleDays);
        var items = await db.Set<ShoppingItem>().AsNoTracking()
            .Where(i => !i.IsPurchased || i.PurchasedAtUtc >= cutoff)
            .OrderBy(i => i.IsPurchased).ThenBy(i => i.Name)
            .ToListAsync(ct);
        return items.Select(ShoppingItemDto.From).ToList();
    }

    public async Task<ShoppingItemDto> AddAsync(SaveItemRequest request, ShoppingItemSource source, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var item = await AddOrMergeAsync(request, source, user.Id, ct);
        await audit.RecordAsync("shopping.item-added", "ShoppingItem", item.Id, $"Added \"{item.Name}\" to the shopping list", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return ShoppingItemDto.From(item);
    }

    public async Task<IReadOnlyList<ShoppingItemDto>> AddManyAsync(BulkAddRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        if (request.Items is null || request.Items.Count == 0) return [];
        if (request.Items.Count > 300) throw new ValidationException("Too many items at once.");

        var added = new List<ShoppingItem>();
        foreach (var r in request.Items)
        {
            if (string.IsNullOrWhiteSpace(r.Name)) continue;
            added.Add(await AddOrMergeAsync(r, request.Source ?? ShoppingItemSource.Generated, user.Id, ct));
        }
        await audit.RecordAsync("shopping.items-added", "ShoppingItem", null, $"Added {added.Count} items to the shopping list", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return added.Distinct().Select(ShoppingItemDto.From).ToList();
    }

    public async Task<ShoppingItemDto> UpdateAsync(Guid id, SaveItemRequest request, CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        var item = await FindItemAsync(id, ct);
        ApplyItem(item, request);
        item.CategoryId = request.CategoryId;
        if (request.CategoryId is not null) await RememberCategoryAsync(item.Name, request.CategoryId, ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return ShoppingItemDto.From(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        var item = await FindItemAsync(id, ct);
        db.Set<ShoppingItem>().Remove(item);
        await audit.RecordAsync("shopping.item-removed", "ShoppingItem", item.Id, $"Removed \"{item.Name}\" from the shopping list", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
    }

    /// <summary>Checks an item off (recording purchase history) or puts it back on the list.</summary>
    public async Task<ShoppingItemDto> TogglePurchasedAsync(Guid id, bool? purchased, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var item = await FindItemAsync(id, ct);
        var target = purchased ?? !item.IsPurchased;
        if (target == item.IsPurchased) return ShoppingItemDto.From(item);

        var now = DateTime.UtcNow;
        item.IsPurchased = target;
        if (target)
        {
            item.PurchasedAtUtc = now;
            item.PurchasedByUserId = user.Id;
            var history = await GetOrCreateHistoryAsync(item.Name, ct);
            history.CategoryId = item.CategoryId ?? history.CategoryId;
            ReplenishmentRules.RecordPurchase(history, now);
            await audit.RecordAsync("shopping.item-purchased", "ShoppingItem", item.Id, $"Bought \"{item.Name}\"", ct);
        }
        else
        {
            item.PurchasedAtUtc = null;
            item.PurchasedByUserId = null;
        }
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return ShoppingItemDto.From(item);
    }

    public async Task<int> ClearPurchasedAsync(CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        var purchased = await db.Set<ShoppingItem>().Where(i => i.IsPurchased).ToListAsync(ct);
        db.Set<ShoppingItem>().RemoveRange(purchased);
        if (purchased.Count > 0)
            await audit.RecordAsync("shopping.cleared", "ShoppingItem", null, $"Cleared {purchased.Count} purchased items", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return purchased.Count;
    }

    /// <summary>
    /// Adds an item, merging into an open item with the same name when quantities can be combined
    /// (or when neither has a quantity, in which case it's already on the list).
    /// </summary>
    private async Task<ShoppingItem> AddOrMergeAsync(SaveItemRequest request, ShoppingItemSource source, Guid userId, CancellationToken ct)
    {
        var name = ValidateName(request.Name);
        var normalized = ItemNames.Normalize(name);
        var openItems = db.Set<ShoppingItem>().Local.Where(i => !i.IsPurchased).ToList();
        openItems.AddRange(await db.Set<ShoppingItem>().Where(i => !i.IsPurchased).ToListAsync(ct));
        var existing = openItems.Distinct().FirstOrDefault(i => ItemNames.Normalize(i.Name) == normalized);

        if (existing is not null)
        {
            if (existing.Quantity is null && request.Quantity is null)
            {
                MergeNote(existing, request.Note);
                return existing;
            }
            if (existing.Quantity is { } q1 && request.Quantity is { } q2 && Units.AreCompatible(existing.Unit, request.Unit))
            {
                (existing.Quantity, existing.Unit) = Combine(q1, existing.Unit, q2, request.Unit);
                MergeNote(existing, request.Note);
                return existing;
            }
        }

        var item = new ShoppingItem { Source = source, AddedByUserId = userId };
        ApplyItem(item, request with { Name = name });
        item.CategoryId = request.CategoryId ?? await PickCategoryAsync(normalized, ct);
        if (request.CategoryId is not null) await RememberCategoryAsync(name, request.CategoryId, ct);
        db.Set<ShoppingItem>().Add(item);
        return item;
    }

    private static (decimal, string?) Combine(decimal q1, string? u1, decimal q2, string? u2)
    {
        var dimension = Units.DimensionOf(u1);
        if (dimension is UnitDimension.Volume or UnitDimension.Weight)
        {
            var total = Units.ToBase(q1, u1!) + Units.ToBase(q2, u2!);
            var metric = Units.Find(u1)!.IsMetric && Units.Find(u2)!.IsMetric;
            return Units.FromBase(total, dimension, metric);
        }
        return (q1 + q2, u1);
    }

    private static void MergeNote(ShoppingItem item, string? note)
    {
        if (string.IsNullOrWhiteSpace(note) || item.Note?.Contains(note.Trim(), StringComparison.OrdinalIgnoreCase) == true) return;
        item.Note = string.IsNullOrEmpty(item.Note) ? note.Trim() : $"{item.Note}; {note.Trim()}";
    }

    private static void ApplyItem(ShoppingItem item, SaveItemRequest request)
    {
        item.Name = ValidateName(request.Name);
        if (request.Quantity is < 0) throw new ValidationException("Quantity can't be negative.");
        item.Quantity = request.Quantity is 0 ? null : request.Quantity;
        item.Unit = string.IsNullOrWhiteSpace(request.Unit) ? null : request.Unit.Trim();
        item.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
    }

    private static string ValidateName(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200) throw new ValidationException("Item name is required (max 200 characters).");
        return name;
    }

    private async Task<ShoppingItem> FindItemAsync(Guid id, CancellationToken ct) =>
        await db.Set<ShoppingItem>().FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Item not found.");

    /// <summary>Category from purchase history, else a keyword guess against the category names.</summary>
    private async Task<Guid?> PickCategoryAsync(string normalized, CancellationToken ct)
    {
        var known = await db.Set<ItemHistory>().AsNoTracking()
            .Where(h => h.NormalizedName == normalized && h.CategoryId != null)
            .Select(h => h.CategoryId).FirstOrDefaultAsync(ct);
        if (known is not null) return known;

        var guess = CategoryGuesser.Guess(normalized);
        if (guess is null) return null;
        var lower = guess.ToLower();
        return await db.Set<ShoppingCategory>().AsNoTracking()
            .Where(c => c.Name.ToLower() == lower)
            .Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
    }

    private async Task RememberCategoryAsync(string name, Guid? categoryId, CancellationToken ct)
    {
        var history = await GetOrCreateHistoryAsync(name, ct);
        history.CategoryId = categoryId;
    }

    private async Task<ItemHistory> GetOrCreateHistoryAsync(string name, CancellationToken ct)
    {
        var normalized = ItemNames.Normalize(name);
        var history = db.Set<ItemHistory>().Local.FirstOrDefault(h => h.NormalizedName == normalized)
            ?? await db.Set<ItemHistory>().FirstOrDefaultAsync(h => h.NormalizedName == normalized, ct);
        if (history is null)
        {
            history = new ItemHistory { NormalizedName = normalized, DisplayName = name.Trim() };
            db.Set<ItemHistory>().Add(history);
        }
        return history;
    }

    // ---- Generate from meals -------------------------------------------------------

    /// <summary>
    /// Builds a consolidated ingredient list from meals in [from, to]. Recipe ingredients are scaled to the
    /// servings planned for each meal; free-text dishes ("rice") are included without a quantity.
    /// Nothing is saved — the user reviews the list and then calls <see cref="AddManyAsync"/>.
    /// </summary>
    public async Task<IReadOnlyList<GeneratedItemDto>> GenerateAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        if (to < from) throw new ValidationException("'to' must be on or after 'from'.");
        if (to.DayNumber - from.DayNumber > 60) throw new ValidationException("Pick at most 60 days.");

        var meals = await db.Set<Meal>().AsNoTracking()
            .Include(m => m.Components).ThenInclude(c => c.Recipe).ThenInclude(r => r!.Ingredients)
            .Where(m => m.Date >= from && m.Date <= to)
            .OrderBy(m => m.Date)
            .ToListAsync(ct);

        var lines = new List<IngredientLine>();
        foreach (var meal in meals)
        {
            foreach (var component in meal.Components)
            {
                if (component.Recipe is { } recipe)
                {
                    var scale = ScaleFactor(recipe.Servings, component.Servings);
                    foreach (var ingredient in recipe.Ingredients.OrderBy(i => i.SortOrder))
                        lines.Add(new IngredientLine(ingredient.Name, ingredient.Quantity * scale, ingredient.Unit, recipe.Name));
                }
                else
                {
                    lines.Add(new IngredientLine(component.Name, null, null, $"{meal.Date:ddd} {meal.MealType.ToString().ToLowerInvariant()}"));
                }
            }
        }

        var consolidated = IngredientConsolidator.Consolidate(lines);
        var onList = (await db.Set<ShoppingItem>().AsNoTracking().Where(i => !i.IsPurchased).Select(i => i.Name).ToListAsync(ct))
            .Select(ItemNames.Normalize).ToHashSet();

        var result = new List<GeneratedItemDto>();
        foreach (var item in consolidated)
        {
            result.Add(new GeneratedItemDto(
                item.Name, item.Quantity, item.Unit, await PickCategoryAsync(item.NormalizedName, ct), item.Sources, onList.Contains(item.NormalizedName)));
        }
        return result;
    }

    /// <summary>How much to multiply a recipe's ingredients by for the planned servings.</summary>
    public static decimal ScaleFactor(decimal recipeServings, decimal? plannedServings) =>
        plannedServings is > 0 && recipeServings > 0 ? plannedServings.Value / recipeServings : 1m;

    // ---- Suggestions / purchase history ---------------------------------------------

    public async Task<IReadOnlyList<SuggestionDto>> SuggestionsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var histories = await db.Set<ItemHistory>().AsNoTracking().Where(h => h.LastPurchasedAtUtc != null).ToListAsync(ct);
        var onList = (await db.Set<ShoppingItem>().AsNoTracking().Where(i => !i.IsPurchased).Select(i => i.Name).ToListAsync(ct))
            .Select(ItemNames.Normalize).ToHashSet();

        return histories
            .Where(h => ReplenishmentRules.IsDue(h, now) && !onList.Contains(h.NormalizedName))
            .Select(h => ToSuggestion(h, now))
            .OrderByDescending(s => s.DaysSinceLastPurchase / Math.Max(1, s.IntervalDays))
            .ToList();
    }

    public async Task<ShoppingItemDto> AddSuggestionAsync(Guid historyId, CancellationToken ct)
    {
        var history = await db.Set<ItemHistory>().AsNoTracking().FirstOrDefaultAsync(h => h.Id == historyId, ct)
            ?? throw new NotFoundException("Suggestion not found.");
        return await AddAsync(new SaveItemRequest(history.DisplayName, null, null, null, history.CategoryId), ShoppingItemSource.Suggestion, ct);
    }

    public async Task DismissSuggestionAsync(Guid historyId, CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        var history = await db.Set<ItemHistory>().FirstOrDefaultAsync(h => h.Id == historyId, ct) ?? throw new NotFoundException("Suggestion not found.");
        ReplenishmentRules.Dismiss(history, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
    }

    public async Task<IReadOnlyList<ItemHistoryDto>> HistoryAsync(CancellationToken ct) =>
        await db.Set<ItemHistory>().AsNoTracking()
            .Where(h => h.LastPurchasedAtUtc != null || h.ExpectedIntervalDays != null)
            .OrderBy(h => h.DisplayName)
            .Select(h => new ItemHistoryDto(h.Id, h.DisplayName, h.CategoryId, h.LastPurchasedAtUtc, h.PurchaseCount, h.AverageIntervalDays, h.ExpectedIntervalDays))
            .ToListAsync(ct);

    public async Task<ItemHistoryDto> UpdateHistoryAsync(Guid id, UpdateHistoryRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        if (request.ExpectedIntervalDays is < 1 or > 730) throw new ValidationException("Interval must be between 1 and 730 days.");
        var h = await db.Set<ItemHistory>().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException();
        h.ExpectedIntervalDays = request.ExpectedIntervalDays;
        h.SuggestionDismissedUntilUtc = null;
        await audit.RecordAsync("shopping.interval-updated", "ItemHistory", h.Id,
            request.ExpectedIntervalDays is { } d ? $"Remind to buy \"{h.DisplayName}\" every {d} days" : $"Cleared reminder interval for \"{h.DisplayName}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Shopping);
        return new ItemHistoryDto(h.Id, h.DisplayName, h.CategoryId, h.LastPurchasedAtUtc, h.PurchaseCount, h.AverageIntervalDays, h.ExpectedIntervalDays);
    }

    public async Task<ShoppingSummaryDto> SummaryAsync(CancellationToken ct)
    {
        var open = await db.Set<ShoppingItem>().CountAsync(i => !i.IsPurchased, ct);
        var suggestions = await SuggestionsAsync(ct);
        return new ShoppingSummaryDto(open, suggestions.Count, suggestions.Take(3).ToList());
    }

    private static SuggestionDto ToSuggestion(ItemHistory h, DateTime now) => new(
        h.Id,
        h.DisplayName,
        h.CategoryId,
        h.LastPurchasedAtUtc,
        Math.Round(ReplenishmentRules.IntervalDays(h) ?? 0, 1),
        (int)Math.Floor((now - h.LastPurchasedAtUtc!.Value).TotalDays),
        h.ExpectedIntervalDays is > 0);
}
