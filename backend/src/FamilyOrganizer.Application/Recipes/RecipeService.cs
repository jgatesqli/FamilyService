using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Recipes;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Recipes;

[Service]
public class RecipeService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IRecipePhotoStore photos,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    public const long MaxPhotoBytes = 15 * 1024 * 1024;

    /// <summary>Photo URL with a version so browsers can cache it forever.</summary>
    public static string? PhotoUrl(Recipe r) =>
        r.PhotoFileName is null ? null : $"/api/recipes/{r.Id}/photo?v={r.UpdatedAtUtc.Ticks}";

    public async Task<IReadOnlyList<RecipeSummaryDto>> ListAsync(string? search, string? category, bool favoritesOnly, CancellationToken ct)
    {
        var query = db.Set<Recipe>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(r =>
                r.Name.ToLower().Contains(term) ||
                (r.Description != null && r.Description.ToLower().Contains(term)) ||
                r.Ingredients.Any(i => i.Name.ToLower().Contains(term)) ||
                r.Categories.Any(c => c.ToLower().Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(r => r.Categories.Contains(category));
        if (favoritesOnly) query = query.Where(r => r.IsFavorite);

        var recipes = await query
            .OrderByDescending(r => r.IsFavorite).ThenBy(r => r.Name)
            .Select(r => new
            {
                Recipe = r,
                IngredientCount = r.Ingredients.Count,
            })
            .ToListAsync(ct);

        return recipes.Select(x => new RecipeSummaryDto(
            x.Recipe.Id, x.Recipe.Name, x.Recipe.Description, x.Recipe.Servings, x.Recipe.PrepMinutes, x.Recipe.CookMinutes,
            x.Recipe.Categories, x.Recipe.IsFavorite, PhotoUrl(x.Recipe), x.IngredientCount)).ToList();
    }

    public async Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken ct)
    {
        var all = await db.Set<Recipe>().AsNoTracking().Select(r => r.Categories).ToListAsync(ct);
        return all.SelectMany(c => c)
            .GroupBy(c => c.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First().Trim())
            .Where(c => c.Length > 0)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<RecipeDto> GetAsync(Guid id, CancellationToken ct) => RecipeDto.From(await LoadAsync(id, ct, tracking: false));

    public async Task<RecipeDto> CreateAsync(SaveRecipeRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        var recipe = new Recipe { CreatedByUserId = user.Id };
        Apply(recipe, request);
        db.Set<Recipe>().Add(recipe);
        await audit.RecordAsync("recipe.created", "Recipe", recipe.Id, $"Added recipe \"{recipe.Name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Recipes);
        return RecipeDto.From(recipe);
    }

    public async Task<RecipeDto> UpdateAsync(Guid id, SaveRecipeRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var recipe = await LoadAsync(id, ct);
        db.Set<RecipeIngredient>().RemoveRange(recipe.Ingredients);
        recipe.Ingredients.Clear();
        Apply(recipe, request);
        // Explicit Add: the new rows already have client-generated keys, which EF would otherwise treat as existing.
        db.Set<RecipeIngredient>().AddRange(recipe.Ingredients);
        recipe.UpdatedAtUtc = DateTime.UtcNow;
        await audit.RecordAsync("recipe.updated", "Recipe", recipe.Id, $"Updated recipe \"{recipe.Name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Recipes, ChangeTopics.Meals);
        return RecipeDto.From(recipe);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var recipe = await LoadAsync(id, ct);
        var photo = recipe.PhotoFileName;
        db.Set<Recipe>().Remove(recipe);
        await audit.RecordAsync("recipe.deleted", "Recipe", recipe.Id, $"Deleted recipe \"{recipe.Name}\"", ct);
        await db.SaveChangesAsync(ct);
        if (photo is not null) photos.Delete(photo);
        await notifier.NotifyAsync(ChangeTopics.Recipes, ChangeTopics.Meals);
    }

    public async Task<RecipeDto> DuplicateAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        var source = await LoadAsync(id, ct, tracking: false);
        var copy = new Recipe
        {
            Name = Truncate($"Copy of {source.Name}", 200),
            Description = source.Description,
            Servings = source.Servings,
            PrepMinutes = source.PrepMinutes,
            CookMinutes = source.CookMinutes,
            Instructions = [.. source.Instructions],
            Notes = source.Notes,
            Categories = [.. source.Categories],
            SourceUrl = source.SourceUrl,
            CreatedByUserId = user.Id,
            Ingredients = source.Ingredients.OrderBy(i => i.SortOrder).Select(i => new RecipeIngredient
            {
                SortOrder = i.SortOrder, Quantity = i.Quantity, Unit = i.Unit, Name = i.Name, Note = i.Note,
            }).ToList(),
        };
        // Photos are not shared between recipes (deleting one would break the other).
        db.Set<Recipe>().Add(copy);
        await audit.RecordAsync("recipe.created", "Recipe", copy.Id, $"Duplicated recipe \"{source.Name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Recipes);
        return RecipeDto.From(copy);
    }

    /// <summary>Favorites are household-wide; any logged-in family member can toggle them.</summary>
    public async Task SetFavoriteAsync(Guid id, bool isFavorite, CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        var recipe = await db.Set<Recipe>().FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Recipe not found.");
        recipe.IsFavorite = isFavorite;
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Recipes);
    }

    public async Task<RecipeDto> SetPhotoAsync(Guid id, Stream content, string fileName, long length, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        if (length > MaxPhotoBytes) throw new ValidationException("Photos can be at most 15 MB.");
        var recipe = await LoadAsync(id, ct);
        var stored = await photos.SaveAsync(content, fileName, ct);
        var old = recipe.PhotoFileName;
        recipe.PhotoFileName = stored;
        recipe.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        if (old is not null) photos.Delete(old);
        await notifier.NotifyAsync(ChangeTopics.Recipes);
        return RecipeDto.From(recipe);
    }

    public async Task DeletePhotoAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var recipe = await LoadAsync(id, ct);
        if (recipe.PhotoFileName is not { } old) return;
        recipe.PhotoFileName = null;
        recipe.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        photos.Delete(old);
        await notifier.NotifyAsync(ChangeTopics.Recipes);
    }

    public async Task<string> GetPhotoPathAsync(Guid id, CancellationToken ct)
    {
        var fileName = await db.Set<Recipe>().AsNoTracking().Where(r => r.Id == id).Select(r => r.PhotoFileName).FirstOrDefaultAsync(ct);
        return (fileName is null ? null : photos.GetPath(fileName)) ?? throw new NotFoundException("No photo.");
    }

    private async Task<Recipe> LoadAsync(Guid id, CancellationToken ct, bool tracking = true)
    {
        var query = db.Set<Recipe>().Include(r => r.Ingredients).AsQueryable();
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Recipe not found.");
    }

    private static void Apply(Recipe recipe, SaveRecipeRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200) throw new ValidationException("Recipe name is required (max 200 characters).");
        if (request.Servings is <= 0 or > 1000) throw new ValidationException("Servings must be between 1 and 1000.");
        if (request.PrepMinutes is < 0 || request.CookMinutes is < 0) throw new ValidationException("Times can't be negative.");

        recipe.Name = name;
        recipe.Description = Clean(request.Description);
        recipe.Servings = request.Servings;
        recipe.PrepMinutes = request.PrepMinutes;
        recipe.CookMinutes = request.CookMinutes;
        recipe.Notes = Clean(request.Notes);
        recipe.SourceUrl = Clean(request.SourceUrl);
        recipe.Instructions = (request.Instructions ?? []).Select(s => s?.Trim() ?? "").Where(s => s.Length > 0).ToList();
        recipe.Categories = (request.Categories ?? [])
            .Select(c => c?.Trim() ?? "").Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();

        var order = 0;
        foreach (var i in request.Ingredients ?? [])
        {
            var ingredientName = i.Name?.Trim();
            if (string.IsNullOrEmpty(ingredientName)) continue;
            if (i.Quantity is < 0) throw new ValidationException($"Quantity for \"{ingredientName}\" can't be negative.");
            recipe.Ingredients.Add(new RecipeIngredient
            {
                RecipeId = recipe.Id,
                SortOrder = order++,
                Quantity = i.Quantity,
                Unit = Clean(i.Unit),
                Name = Truncate(ingredientName, 200),
                Note = Clean(i.Note),
            });
        }
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Truncate(string s, int max) => s.Length > max ? s[..max] : s;
}
