using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Meals;
using FamilyOrganizer.Domain.Recipes;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Meals;

public record MealComponentDto(Guid Id, string Name, Guid? RecipeId, string? RecipeName, decimal? Servings);

public record MealDto(
    Guid Id,
    DateOnly Date,
    MealType MealType,
    string? Title,
    TimeOnly? Time,
    string? Notes,
    string DisplayName,
    IReadOnlyList<MealComponentDto> Components);

public record MealComponentInput(string? Name, Guid? RecipeId, decimal? Servings);

public record SaveMealRequest(
    DateOnly Date,
    MealType MealType,
    string? Title,
    TimeOnly? Time,
    string? Notes,
    IReadOnlyList<MealComponentInput>? Components);

public record CopyMealRequest(DateOnly Date, MealType? MealType);

[Service]
public class MealService(IAppDbContext db, ICurrentUser currentUser, IAuditLog audit, IChangeNotifier notifier)
{
    public const int MaxRangeDays = 120;

    public async Task<IReadOnlyList<MealDto>> ListAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from) throw new ValidationException("'to' must be on or after 'from'.");
        if (to.DayNumber - from.DayNumber > MaxRangeDays) throw new ValidationException($"Date range can be at most {MaxRangeDays} days.");

        var meals = await db.Set<Meal>().AsNoTracking()
            .Include(m => m.Components).ThenInclude(c => c.Recipe)
            .Where(m => m.Date >= from && m.Date <= to)
            .OrderBy(m => m.Date).ThenBy(m => m.MealType).ThenBy(m => m.Time)
            .ToListAsync(ct);
        return meals.Select(ToDto).ToList();
    }

    public async Task<MealDto> GetAsync(Guid id, CancellationToken ct) => ToDto(await LoadAsync(id, ct, tracking: false));

    public async Task<MealDto> CreateAsync(SaveMealRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        var meal = new Meal { CreatedByUserId = user.Id };
        await ApplyAsync(meal, request, ct);
        db.Set<Meal>().Add(meal);
        await audit.RecordAsync("meal.created", "Meal", meal.Id, $"Planned {Describe(meal)}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Meals, ChangeTopics.Calendar);
        return await GetAsync(meal.Id, ct);
    }

    public async Task<MealDto> UpdateAsync(Guid id, SaveMealRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var meal = await LoadAsync(id, ct);
        db.Set<MealComponent>().RemoveRange(meal.Components);
        meal.Components.Clear();
        await ApplyAsync(meal, request, ct);
        // Explicit Add: new rows have client-generated keys, which EF would otherwise treat as existing.
        db.Set<MealComponent>().AddRange(meal.Components);
        await audit.RecordAsync("meal.updated", "Meal", meal.Id, $"Updated {Describe(meal)}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Meals, ChangeTopics.Calendar);
        return await GetAsync(meal.Id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var meal = await LoadAsync(id, ct);
        db.Set<Meal>().Remove(meal);
        await audit.RecordAsync("meal.deleted", "Meal", meal.Id, $"Removed {Describe(meal)}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Meals, ChangeTopics.Calendar);
    }

    /// <summary>Copies a meal (with its components) to another day, e.g. for leftovers or a weekly favorite.</summary>
    public async Task<MealDto> CopyAsync(Guid id, CopyMealRequest request, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        var source = await LoadAsync(id, ct, tracking: false);
        var copy = new Meal
        {
            Date = request.Date,
            MealType = request.MealType ?? source.MealType,
            Title = source.Title,
            Time = source.Time,
            Notes = source.Notes,
            CreatedByUserId = user.Id,
            Components = source.Components.OrderBy(c => c.SortOrder).Select(c => new MealComponent
            {
                SortOrder = c.SortOrder, Name = c.Name, RecipeId = c.RecipeId, Servings = c.Servings,
            }).ToList(),
        };
        foreach (var c in copy.Components) c.MealId = copy.Id;
        db.Set<Meal>().Add(copy);
        await audit.RecordAsync("meal.created", "Meal", copy.Id, $"Copied {Describe(source)} to {copy.Date:ddd MMM d}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Meals, ChangeTopics.Calendar);
        return await GetAsync(copy.Id, ct);
    }

    private async Task<Meal> LoadAsync(Guid id, CancellationToken ct, bool tracking = true)
    {
        var query = db.Set<Meal>().Include(m => m.Components).ThenInclude(c => c.Recipe).AsQueryable();
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(m => m.Id == id, ct) ?? throw new NotFoundException("Meal not found.");
    }

    private async Task ApplyAsync(Meal meal, SaveMealRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.MealType)) throw new ValidationException("Unknown meal type.");
        var components = request.Components ?? [];
        var title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim();
        if (title is null && components.All(c => string.IsNullOrWhiteSpace(c.Name) && c.RecipeId is null))
            throw new ValidationException("Give the meal a name or add at least one dish.");
        if (title?.Length > 200) throw new ValidationException("Meal name is too long.");

        var recipeIds = components.Where(c => c.RecipeId is not null).Select(c => c.RecipeId!.Value).Distinct().ToList();
        var recipeNames = await db.Set<Recipe>().AsNoTracking()
            .Where(r => recipeIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Name, ct);

        meal.Date = request.Date;
        meal.MealType = request.MealType;
        meal.Title = title;
        meal.Time = request.Time;
        meal.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        var order = 0;
        foreach (var c in components)
        {
            if (c.RecipeId is { } rid && !recipeNames.ContainsKey(rid)) throw new ValidationException("A linked recipe no longer exists.");
            if (c.Servings is <= 0 or > 1000) throw new ValidationException("Servings must be between 1 and 1000.");
            var name = string.IsNullOrWhiteSpace(c.Name) ? (c.RecipeId is { } id ? recipeNames[id] : null) : c.Name.Trim();
            if (name is null) continue;
            meal.Components.Add(new MealComponent
            {
                MealId = meal.Id,
                SortOrder = order++,
                Name = name.Length > 200 ? name[..200] : name,
                RecipeId = c.RecipeId,
                Servings = c.RecipeId is null ? null : c.Servings,
            });
        }
    }

    public static string DisplayName(Meal meal)
    {
        if (!string.IsNullOrWhiteSpace(meal.Title)) return meal.Title;
        var names = meal.Components.OrderBy(c => c.SortOrder).Select(c => c.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
        return names.Count switch
        {
            0 => meal.MealType.ToString(),
            1 => names[0],
            _ => string.Join(", ", names.Take(names.Count - 1)) + " & " + names[^1],
        };
    }

    private static string Describe(Meal meal) => $"{meal.MealType.ToString().ToLowerInvariant()} \"{DisplayName(meal)}\" on {meal.Date:ddd MMM d}";

    private static MealDto ToDto(Meal m) => new(
        m.Id, m.Date, m.MealType, m.Title, m.Time, m.Notes, DisplayName(m),
        m.Components.OrderBy(c => c.SortOrder)
            .Select(c => new MealComponentDto(c.Id, c.Name, c.RecipeId, c.Recipe?.Name, c.Servings))
            .ToList());
}
