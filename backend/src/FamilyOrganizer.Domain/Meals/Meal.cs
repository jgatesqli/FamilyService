using FamilyOrganizer.Domain.Common;
using FamilyOrganizer.Domain.Recipes;

namespace FamilyOrganizer.Domain.Meals;

public enum MealType
{
    Breakfast,
    Lunch,
    Dinner,
    Snack,
}

public class Meal : Entity
{
    public DateOnly Date { get; set; }
    public MealType MealType { get; set; } = MealType.Dinner;

    /// <summary>Optional name, e.g. "Taco Tuesday". When empty the components are shown.</summary>
    public string? Title { get; set; }

    /// <summary>Optional time used to place the meal on the calendar.</summary>
    public TimeOnly? Time { get; set; }
    public string? Notes { get; set; }

    public List<MealComponent> Components { get; set; } = [];
    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>A part of a meal: free text ("rice") or a linked recipe.</summary>
public class MealComponent : Entity
{
    public Guid MealId { get; set; }
    public int SortOrder { get; set; }
    public string Name { get; set; } = "";
    public Guid? RecipeId { get; set; }
    public Recipe? Recipe { get; set; }

    /// <summary>Servings to make when a recipe is linked; null means the recipe's own servings.</summary>
    public decimal? Servings { get; set; }
}
