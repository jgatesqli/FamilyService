using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Recipes;

public class Recipe : Entity
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public decimal Servings { get; set; } = 4;
    public int? PrepMinutes { get; set; }
    public int? CookMinutes { get; set; }
    public List<RecipeIngredient> Ingredients { get; set; } = [];
    public List<string> Instructions { get; set; } = [];
    public string? Notes { get; set; }
    public List<string> Categories { get; set; } = [];
    public bool IsFavorite { get; set; }
    public string? SourceUrl { get; set; }

    /// <summary>Stored file name of the recipe photo in the recipe photo folder.</summary>
    public string? PhotoFileName { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class RecipeIngredient : Entity
{
    public Guid RecipeId { get; set; }
    public int SortOrder { get; set; }
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public string Name { get; set; } = "";
    public string? Note { get; set; }
}
