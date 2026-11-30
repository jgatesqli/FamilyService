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

    /// <summary>Basic food keeps a pet fed; special food also gives XP (once per pet per day).</summary>
    public const int FoodPrice = 0;
    public const int SpecialFoodPrice = 5;
    public const int WaterPrice = 0;

    // XP for each kind of care. Every source is once a day or capped, so a pet earns at most
    // SpecialFoodXp + WaterXp + PlayXp * PlaysPerDay + ScoopXp = 90 XP a day.
    public const int SpecialFoodXp = 40;
    public const int WaterXp = 10;
    public const int PlayXp = 10;
    public const int ScoopXp = 10;

    /// <summary>Plays that earn XP per pet per day, at least <see cref="PlayGap"/> apart. Extra plays are just for fun.</summary>
    public const int PlaysPerDay = 3;
    public static readonly TimeSpan PlayGap = TimeSpan.FromHours(1);

    public const int MaxLevel = 100;

    /// <summary>Coins earned for each poop scooped.</summary>
    public const int PoopReward = 2;
}
