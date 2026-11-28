using FamilyOrganizer.Domain.Recipes;

namespace FamilyOrganizer.Application.Recipes;

public record IngredientDto(Guid? Id, decimal? Quantity, string? Unit, string Name, string? Note);

/// <summary>Card/list view of a recipe.</summary>
public record RecipeSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Servings,
    int? PrepMinutes,
    int? CookMinutes,
    IReadOnlyList<string> Categories,
    bool IsFavorite,
    string? PhotoUrl,
    int IngredientCount);

public record RecipeDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Servings,
    int? PrepMinutes,
    int? CookMinutes,
    IReadOnlyList<IngredientDto> Ingredients,
    IReadOnlyList<string> Instructions,
    string? Notes,
    IReadOnlyList<string> Categories,
    bool IsFavorite,
    string? SourceUrl,
    string? PhotoUrl,
    Guid? CreatedByUserId,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static RecipeDto From(Recipe r) => new(
        r.Id, r.Name, r.Description, r.Servings, r.PrepMinutes, r.CookMinutes,
        r.Ingredients.OrderBy(i => i.SortOrder).Select(i => new IngredientDto(i.Id, i.Quantity, i.Unit, i.Name, i.Note)).ToList(),
        r.Instructions, r.Notes, r.Categories, r.IsFavorite, r.SourceUrl, RecipeService.PhotoUrl(r),
        r.CreatedByUserId, r.CreatedAtUtc, r.UpdatedAtUtc);
}

public record SaveRecipeRequest(
    string Name,
    string? Description,
    decimal Servings,
    int? PrepMinutes,
    int? CookMinutes,
    IReadOnlyList<IngredientDto>? Ingredients,
    IReadOnlyList<string>? Instructions,
    string? Notes,
    IReadOnlyList<string>? Categories,
    string? SourceUrl);

public record FavoriteRequest(bool IsFavorite);

/// <summary>Stores recipe photos on disk (implemented in Infrastructure).</summary>
public interface IRecipePhotoStore
{
    /// <summary>Validates, auto-orients, resizes and saves an image; returns the stored file name.</summary>
    Task<string> SaveAsync(Stream content, string originalFileName, CancellationToken ct);

    void Delete(string fileName);

    /// <summary>Full path of a stored photo, or null when it doesn't exist.</summary>
    string? GetPath(string fileName);
}
