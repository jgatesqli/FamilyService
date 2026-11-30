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

    // ---- Habitats ----------------------------------------------------------------------------

    /// <summary>What each habitat costs, by how many the member already has (the first is free).</summary>
    public static readonly int[] HabitatPrices = [0, 250, 500, 750, 1000];

    public static int MaxHabitats => HabitatPrices.Length;

    /// <summary>Making room for one more pet in a habitat.</summary>
    public const int SlotPrice = 250;

    public const int MaxCapacity = 10;

    /// <summary>Decorations a habitat can hold: 3, plus 2 for every extra pet slot.</summary>
    public static int DecorationSlots(int capacity) => 3 + 2 * (capacity - 1);

    public static readonly string[] Backgrounds = ["auto", "sunny", "rainy", "snowy", "fall", "summer", "winter"];

    /// <summary>Decorations for sale. Small ones can also stand in front of the pets.</summary>
    public static readonly IReadOnlyDictionary<string, (string Name, int Price, bool Small)> Decorations =
        new Dictionary<string, (string, int, bool)>
        {
            ["small-rock"] = ("Small rock", 10, true),
            ["big-rock"] = ("Big rock", 20, false),
            ["bush"] = ("Bush", 15, true),
            ["flowers"] = ("Flowers", 15, true),
            ["mushroom"] = ("Mushroom", 15, true),
            ["log"] = ("Log", 20, true),
            ["cactus"] = ("Cactus", 25, true),
            ["hydrant"] = ("Fire hydrant", 20, true),
            ["fence"] = ("Fence", 25, false),
            ["web"] = ("Web corner", 25, false),
            ["snowman"] = ("Snowman", 30, false),
            ["pine-tree"] = ("Pine tree", 40, false),
            ["oak-tree"] = ("Oak tree", 40, false),
            ["palm-tree"] = ("Palm tree", 50, false),
            ["pond"] = ("Pond", 60, false),
            ["pet-house"] = ("Pet house", 75, false),
        };

    // ---- Running away ------------------------------------------------------------------------

    /// <summary>Days without food or water before a pet runs away (it's very sad the day before).</summary>
    public const int RunAwayDays = 4;

    /// <summary>A come-back treat costs the same as adopting the species new.</summary>
    public static int CallBackPrice(string species) => Species.TryGetValue(species, out var info) ? info.Price : 0;
}
