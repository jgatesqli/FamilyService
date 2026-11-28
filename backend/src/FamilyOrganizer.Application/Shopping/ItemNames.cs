using System.Text.RegularExpressions;

namespace FamilyOrganizer.Application.Shopping;

/// <summary>Normalizes item names so "Tomatoes", "tomato " and "TOMATO" match.</summary>
public static partial class ItemNames
{
    private static readonly HashSet<string> Invariant = new(StringComparer.OrdinalIgnoreCase)
    {
        "hummus", "couscous", "asparagus", "molasses", "swiss", "brussels", "citrus", "grits", "oats", "lettuce",
        "cheese", "rice", "series", "species", "bus", "gas", "dress",
    };

    /// <summary>Plurals of words whose singular ends in "ie".</summary>
    private static readonly HashSet<string> IeWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "cookies", "pies", "brownies", "smoothies", "veggies", "movies", "hoagies", "quickies", "rotinies",
    };

    public static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var cleaned = Whitespace().Replace(name.Trim().ToLowerInvariant(), " ").Trim(' ', '.', ',', ';', ':', '-');
        var space = cleaned.LastIndexOf(' ');
        var last = space < 0 ? cleaned : cleaned[(space + 1)..];
        var singular = Singularize(last);
        return space < 0 ? singular : cleaned[..(space + 1)] + singular;
    }

    /// <summary>Very small English singularizer for grocery words (last word only).</summary>
    public static string Singularize(string word)
    {
        if (word.Length < 4 || Invariant.Contains(word)) return word;
        if (IeWords.Contains(word)) return word[..^1];                 // cookies -> cookie
        if (word.EndsWith("ies")) return word[..^3] + "y";            // berries -> berry
        if (word.EndsWith("oes")) return word[..^2];                   // tomatoes -> tomato
        if (word.EndsWith("ches") || word.EndsWith("shes") || word.EndsWith("sses") || word.EndsWith("xes"))
            return word[..^2];                                          // peaches -> peach, boxes -> box
        if (word.EndsWith('s') && !word.EndsWith("ss") && !word.EndsWith("us") && !word.EndsWith("is"))
            return word[..^1];                                          // onions -> onion
        return word;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
