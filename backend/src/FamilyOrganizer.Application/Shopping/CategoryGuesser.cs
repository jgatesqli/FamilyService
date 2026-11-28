using System.Text.RegularExpressions;

namespace FamilyOrganizer.Application.Shopping;

/// <summary>
/// Best-effort category for items never bought before, matched against the default category names.
/// Purchase history always wins over this guess.
/// </summary>
public static class CategoryGuesser
{
    // Order matters: more specific groups first ("orange juice" is a beverage, "peanut butter" is pantry,
    // "chicken broth" is pantry, "ice cream" is frozen).
    private static readonly (string Category, string[] Words)[] Rules =
    [
        ("Frozen", ["frozen", "ice cream", "popsicle", "ice"]),
        ("Household", ["paper towel", "toilet paper", "detergent", "dish soap", "dishwasher", "trash bag", "garbage bag", "foil", "plastic wrap",
            "sponge", "battery", "bleach", "cleaner", "napkin", "light bulb", "zip bag", "ziploc"]),
        ("Personal Care", ["soap", "shampoo", "conditioner", "toothpaste", "toothbrush", "deodorant", "lotion", "floss", "razor", "tissue",
            "sunscreen", "body wash", "mouthwash", "band-aid", "bandage"]),
        ("Beverages", ["juice", "soda", "coffee", "tea", "water", "sparkling water", "wine", "beer", "lemonade"]),
        ("Pantry", ["flour", "sugar", "salt", "oil", "olive oil", "vinegar", "rice", "pasta", "spaghetti", "noodle", "bean", "sauce", "spice",
            "cereal", "oat", "oatmeal", "broth", "stock", "honey", "syrup", "baking soda", "baking powder", "vanilla", "cinnamon", "cumin",
            "paprika", "oregano", "pepper flake", "peanut butter", "jam", "jelly", "cracker", "chip", "nut", "almond", "walnut", "soy sauce",
            "ketchup", "mustard", "mayonnaise", "mayo", "salsa", "canned", "tomato paste", "chocolate chip", "cocoa", "yeast", "breadcrumb"]),
        ("Dairy & Eggs", ["milk", "cheese", "butter", "yogurt", "cream", "egg", "sour cream", "cheddar", "mozzarella", "parmesan", "half and half"]),
        ("Meat & Seafood", ["chicken", "beef", "pork", "turkey", "bacon", "sausage", "ham", "steak", "fish", "salmon", "shrimp", "tuna",
            "ground beef", "ground turkey", "meatball", "tilapia", "cod"]),
        ("Bakery", ["bread", "bun", "roll", "bagel", "tortilla", "muffin", "croissant", "pita", "baguette"]),
        ("Produce", ["apple", "banana", "lettuce", "tomato", "onion", "green onion", "garlic", "potato", "carrot", "pepper", "bell pepper",
            "celery", "lemon", "lime", "avocado", "spinach", "broccoli", "cucumber", "berry", "grape", "orange", "cilantro", "parsley", "basil",
            "mushroom", "zucchini", "corn", "ginger", "kale", "cabbage", "squash", "vegetable", "fruit", "herb", "scallion", "pear", "peach",
            "melon", "cauliflower", "asparagus", "green bean", "jalapeno", "mixed vegetable"]),
    ];

    private static readonly (string Category, Regex Pattern)[] Compiled = Rules
        .Select(r => (r.Category, new Regex(
            @"(^|\s)(" + string.Join("|", r.Words.Select(Regex.Escape)) + @")($|\s)|(" + string.Join("|", r.Words.Where(w => w.Length >= 5).Select(Regex.Escape)) + ")$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant)))
        .ToArray();

    /// <summary>Matches whole words/phrases, plus compound endings like "strawberry" → berry.</summary>
    public static string? Guess(string normalizedName)
    {
        foreach (var (category, pattern) in Compiled)
            if (pattern.IsMatch(normalizedName))
                return category;
        return null;
    }
}
