namespace FamilyOrganizer.Application.Pets;

/// <summary>What the pet store sells and for how many coins. The server's prices are the ones charged.</summary>
public static class PetCatalog
{
    public static readonly IReadOnlyDictionary<string, (string Name, int Price)> Species = new Dictionary<string, (string, int)>
    {
        ["cat"] = ("Cat", 100),
        ["dog"] = ("Dog", 100),
        ["monkey"] = ("Monkey", 150),
        ["fuzzling"] = ("Fuzzling", 200),
        ["dragon"] = ("Baby Dragon", 250),
        ["truck"] = ("Monster Truck", 300),
        ["frog"] = ("Frog", 120),
        ["spider"] = ("Spider", 150),
        ["snake"] = ("Snake", 175),
    };

    /// <summary>Color combos per species; the first is the default. Must match the client's skins.js.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Skins = new Dictionary<string, string[]>
    {
        ["cat"] = ["tabby", "gray", "midnight"],
        ["dog"] = ["brown", "dalmatian", "golden"],
        ["monkey"] = ["brown", "golden", "snow"],
        ["fuzzling"] = ["lavender", "mint", "cotton"],
        ["dragon"] = ["emerald", "ruby", "ice"],
        ["truck"] = ["red", "blue", "green"],
        ["frog"] = ["green", "blue", "golden"],
        ["spider"] = ["charcoal", "jumper", "peacock"],
        ["snake"] = ["green", "coral", "sky"],
    };

    public const int FoodPrice = 5;
    public const int WaterPrice = 2;

    /// <summary>Coins earned for each poop scooped.</summary>
    public const int PoopReward = 2;
}
