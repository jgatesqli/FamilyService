namespace FamilyOrganizer.Application.Shopping;

public enum UnitDimension
{
    /// <summary>No unit ("3 eggs") — quantities add up directly.</summary>
    Count,
    Volume,
    Weight,

    /// <summary>A unit we don't know how to convert ("2 cans"); only identical units combine.</summary>
    Other,
}

/// <summary>A unit we know: its canonical name, dimension, and size in base units (ml or g).</summary>
public record KnownUnit(string Name, UnitDimension Dimension, decimal BaseFactor, bool IsMetric);

/// <summary>Recognizes common cooking units and converts between compatible ones.</summary>
public static class Units
{
    private static readonly KnownUnit Tsp = new("tsp", UnitDimension.Volume, 4.92892m, false);
    private static readonly KnownUnit Tbsp = new("tbsp", UnitDimension.Volume, 14.7868m, false);
    private static readonly KnownUnit FlOz = new("fl oz", UnitDimension.Volume, 29.5735m, false);
    private static readonly KnownUnit Cup = new("cup", UnitDimension.Volume, 236.588m, false);
    private static readonly KnownUnit Pint = new("pint", UnitDimension.Volume, 473.176m, false);
    private static readonly KnownUnit Quart = new("quart", UnitDimension.Volume, 946.353m, false);
    private static readonly KnownUnit Gallon = new("gallon", UnitDimension.Volume, 3785.41m, false);
    private static readonly KnownUnit Ml = new("ml", UnitDimension.Volume, 1m, true);
    private static readonly KnownUnit L = new("l", UnitDimension.Volume, 1000m, true);
    private static readonly KnownUnit Oz = new("oz", UnitDimension.Weight, 28.3495m, false);
    private static readonly KnownUnit Lb = new("lb", UnitDimension.Weight, 453.592m, false);
    private static readonly KnownUnit G = new("g", UnitDimension.Weight, 1m, true);
    private static readonly KnownUnit Kg = new("kg", UnitDimension.Weight, 1000m, true);

    private static readonly Dictionary<string, KnownUnit> Aliases = BuildAliases();

    private static Dictionary<string, KnownUnit> BuildAliases()
    {
        var map = new Dictionary<string, KnownUnit>(StringComparer.OrdinalIgnoreCase);
        void Add(KnownUnit unit, params string[] names)
        {
            foreach (var n in names) map[n] = unit;
        }

        Add(Tsp, "tsp", "t", "tsps", "teaspoon", "teaspoons");
        Add(Tbsp, "tbsp", "tbs", "tbl", "tbsps", "tablespoon", "tablespoons", "T");
        Add(FlOz, "fl oz", "floz", "fl. oz", "fl. oz.", "fluid ounce", "fluid ounces");
        Add(Cup, "cup", "cups", "c");
        Add(Pint, "pint", "pints", "pt");
        Add(Quart, "quart", "quarts", "qt");
        Add(Gallon, "gallon", "gallons", "gal");
        Add(Ml, "ml", "milliliter", "milliliters", "millilitre", "millilitres", "mL");
        Add(L, "l", "liter", "liters", "litre", "litres", "L");
        Add(Oz, "oz", "ounce", "ounces");
        Add(Lb, "lb", "lbs", "pound", "pounds");
        Add(G, "g", "gram", "grams", "gr");
        Add(Kg, "kg", "kilogram", "kilograms", "kilo", "kilos");
        return map;
    }

    /// <summary>Looks up a unit; "T" (tablespoon) vs "t" (teaspoon) is case-sensitive, everything else is not.</summary>
    public static KnownUnit? Find(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit)) return null;
        var u = unit.Trim().TrimEnd('.');
        if (u == "T") return Tbsp;
        if (u == "t") return Tsp;
        return Aliases.GetValueOrDefault(u);
    }

    public static UnitDimension DimensionOf(string? unit) =>
        string.IsNullOrWhiteSpace(unit) ? UnitDimension.Count : Find(unit)?.Dimension ?? UnitDimension.Other;

    /// <summary>Canonical spelling for known units; otherwise the trimmed lower-case input.</summary>
    public static string? Canonical(string? unit) =>
        string.IsNullOrWhiteSpace(unit) ? null : Find(unit)?.Name ?? unit.Trim().ToLowerInvariant();

    public static bool AreCompatible(string? a, string? b)
    {
        var da = DimensionOf(a);
        var db = DimensionOf(b);
        if (da != db) return false;
        return da != UnitDimension.Other || Canonical(a) == Canonical(b);
    }

    /// <summary>Converts a quantity in a known volume/weight unit to base units (ml or g).</summary>
    public static decimal ToBase(decimal quantity, string unit) =>
        quantity * (Find(unit)?.BaseFactor ?? throw new ArgumentException($"Unknown unit '{unit}'"));

    /// <summary>
    /// Picks a readable unit for a total in base units: US units if any input was US, else metric.
    /// </summary>
    public static (decimal Quantity, string Unit) FromBase(decimal baseAmount, UnitDimension dimension, bool preferMetric)
    {
        KnownUnit unit;
        if (dimension == UnitDimension.Volume)
        {
            if (preferMetric) unit = baseAmount >= 1000m ? L : Ml;
            else if (baseAmount < Tbsp.BaseFactor) unit = Tsp;
            else if (baseAmount < Cup.BaseFactor / 4) unit = Tbsp;
            else if (baseAmount < Gallon.BaseFactor) unit = Cup;
            else unit = Gallon;
        }
        else if (dimension == UnitDimension.Weight)
        {
            if (preferMetric) unit = baseAmount >= 1000m ? Kg : G;
            else unit = baseAmount >= Lb.BaseFactor ? Lb : Oz;
        }
        else
        {
            throw new ArgumentException("Only volume and weight can be converted.");
        }
        var value = baseAmount / unit.BaseFactor;
        // Metric amounts read best as decimals (1.1 kg, 250 g); US amounts as kitchen fractions.
        return (unit.IsMetric ? Math.Round(value, value >= 10 ? 0 : 2) : Round(value), unit.Name);
    }

    /// <summary>Rounds to a cooking-friendly precision (eighths for small amounts).</summary>
    public static decimal Round(decimal value)
    {
        if (value >= 10) return Math.Round(value, 1);
        var eighths = Math.Round(value * 8m, MidpointRounding.AwayFromZero) / 8m;
        // Keep thirds (1/3, 2/3) when that is clearly what was meant.
        var thirds = Math.Round(value * 3m, MidpointRounding.AwayFromZero) / 3m;
        var best = Math.Abs(thirds - value) < Math.Abs(eighths - value) ? Math.Round(thirds, 3) : eighths;
        return best == 0 && value > 0 ? Math.Round(value, 3) : best;
    }
}
