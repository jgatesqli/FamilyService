using FamilyOrganizer.Application.Shopping;
using FamilyOrganizer.Domain.Shopping;

namespace FamilyOrganizer.Tests.Shopping;

public class UnitsTests
{
    [Theory]
    [InlineData("tsp", UnitDimension.Volume)]
    [InlineData("Tablespoons", UnitDimension.Volume)]
    [InlineData("cups", UnitDimension.Volume)]
    [InlineData("fl oz", UnitDimension.Volume)]
    [InlineData("oz", UnitDimension.Weight)]
    [InlineData("lbs", UnitDimension.Weight)]
    [InlineData("kg", UnitDimension.Weight)]
    [InlineData(null, UnitDimension.Count)]
    [InlineData("", UnitDimension.Count)]
    [InlineData("can", UnitDimension.Other)]
    public void Dimension_is_detected(string? unit, UnitDimension expected) => Assert.Equal(expected, Units.DimensionOf(unit));

    [Fact]
    public void Capital_T_is_tablespoon_and_lowercase_t_is_teaspoon()
    {
        Assert.Equal("tbsp", Units.Canonical("T"));
        Assert.Equal("tsp", Units.Canonical("t"));
    }

    [Fact]
    public void Compatibility_rules()
    {
        Assert.True(Units.AreCompatible("cup", "tbsp"));
        Assert.True(Units.AreCompatible("lb", "g"));
        Assert.False(Units.AreCompatible("cup", "lb"));
        Assert.True(Units.AreCompatible("can", "cans") == false); // unknown units must match exactly
        Assert.True(Units.AreCompatible("can", "can"));
        Assert.True(Units.AreCompatible(null, ""));
    }

    [Theory]
    [InlineData(0.333, 0.333)]
    [InlineData(0.5, 0.5)]
    [InlineData(1.24, 1.25)]
    [InlineData(2.667, 2.667)]
    [InlineData(12.34, 12.3)]
    public void Rounds_to_kitchen_friendly_values(decimal input, decimal expected) => Assert.Equal(expected, Units.Round(input));
}

public class ItemNamesTests
{
    [Theory]
    [InlineData("Tomatoes", "tomato")]
    [InlineData("  Green   Onions ", "green onion")]
    [InlineData("Berries", "berry")]
    [InlineData("peaches", "peach")]
    [InlineData("cookies", "cookie")]
    [InlineData("eggs", "egg")]
    [InlineData("rice", "rice")]
    [InlineData("hummus", "hummus")]
    [InlineData("olives", "olive")]
    [InlineData("glass", "glass")]
    [InlineData("Swiss cheese", "swiss cheese")]
    public void Normalizes(string input, string expected) => Assert.Equal(expected, ItemNames.Normalize(input));
}

public class IngredientConsolidatorTests
{
    [Fact]
    public void Combines_compatible_volumes_into_a_readable_unit()
    {
        var result = IngredientConsolidator.Consolidate(
        [
            new IngredientLine("milk", 1, "cup", "Pancakes"),
            new IngredientLine("Milk", 4, "tbsp", "Mac & cheese"),
        ]);

        var milk = Assert.Single(result);
        Assert.Equal(1.25m, milk.Quantity);
        Assert.Equal("cup", milk.Unit);
        Assert.Equal(["Pancakes", "Mac & cheese"], milk.Sources);
    }

    [Fact]
    public void Combines_weights_and_switches_to_pounds()
    {
        var result = IngredientConsolidator.Consolidate(
        [
            new IngredientLine("ground beef", 12, "oz", "Tacos"),
            new IngredientLine("ground beef", 1, "lb", "Chili"),
        ]);

        var beef = Assert.Single(result);
        Assert.Equal("lb", beef.Unit);
        Assert.Equal(1.75m, beef.Quantity);
    }

    [Fact]
    public void Metric_inputs_stay_metric()
    {
        var result = IngredientConsolidator.Consolidate(
        [
            new IngredientLine("flour", 600, "g", "Bread"),
            new IngredientLine("flour", 0.5m, "kg", "Pizza"),
        ]);
        var flour = Assert.Single(result);
        Assert.Equal("kg", flour.Unit);
        Assert.Equal(1.1m, flour.Quantity);
    }

    [Fact]
    public void Plurals_and_counts_combine()
    {
        var result = IngredientConsolidator.Consolidate(
        [
            new IngredientLine("Eggs", 2, null, "Pancakes"),
            new IngredientLine("egg", 1, null, "Meatloaf"),
        ]);
        var eggs = Assert.Single(result);
        Assert.Equal(3m, eggs.Quantity);
        Assert.Null(eggs.Unit);
    }

    [Fact]
    public void Incompatible_units_stay_separate()
    {
        var result = IngredientConsolidator.Consolidate(
        [
            new IngredientLine("butter", 0.5m, "cup", "Cookies"),
            new IngredientLine("butter", 4, "oz", "Sauce"),
            new IngredientLine("tomatoes", 2, "can", "Chili"),
            new IngredientLine("tomato", 3, null, "Salad"),
        ]);
        Assert.Equal(4, result.Count);
    }

    [Fact]
    public void Mentions_without_quantity_are_folded_into_quantified_lines()
    {
        var result = IngredientConsolidator.Consolidate(
        [
            new IngredientLine("salt", null, null, "Soup"),
            new IngredientLine("salt", 1, "tsp", "Bread"),
            new IngredientLine("rice", null, null, "Tue dinner"),
        ]);

        Assert.Equal(2, result.Count);
        var salt = result.Single(r => r.NormalizedName == "salt");
        Assert.Equal(1m, salt.Quantity);
        Assert.Contains("Soup", salt.Sources);
        Assert.Null(result.Single(r => r.NormalizedName == "rice").Quantity);
    }

    [Theory]
    [InlineData(4, 8, 2)]
    [InlineData(4, null, 1)]
    [InlineData(6, 3, 0.5)]
    public void Scale_factor(decimal recipeServings, int? planned, decimal expected) =>
        Assert.Equal(expected, ShoppingService.ScaleFactor(recipeServings, planned));
}

public class CategoryGuesserTests
{
    [Theory]
    [InlineData("orange juice", "Beverages")]
    [InlineData("steak", "Meat & Seafood")]
    [InlineData("pecan", null)]
    [InlineData("peanut butter", "Pantry")]
    [InlineData("chicken broth", "Pantry")]
    [InlineData("ice cream", "Frozen")]
    [InlineData("strawberry", "Produce")]
    [InlineData("dish soap", "Household")]
    [InlineData("toothpaste", "Personal Care")]
    [InlineData("cheddar cheese", "Dairy & Eggs")]
    [InlineData("egg", "Dairy & Eggs")]
    [InlineData("eggplant", null)]
    public void Guesses(string name, string? expected) => Assert.Equal(expected, CategoryGuesser.Guess(name));
}

public class ReplenishmentRulesTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Average_interval_tracks_purchases_and_ignores_same_trip()
    {
        var h = new ItemHistory();
        ReplenishmentRules.RecordPurchase(h, Start);
        ReplenishmentRules.RecordPurchase(h, Start.AddHours(2)); // same trip
        ReplenishmentRules.RecordPurchase(h, Start.AddDays(10));
        ReplenishmentRules.RecordPurchase(h, Start.AddDays(30));

        Assert.Equal(3, h.PurchaseCount);
        Assert.Equal(15, h.AverageIntervalDays!.Value, 3);
    }

    [Fact]
    public void Needs_two_purchases_unless_interval_is_set()
    {
        var h = new ItemHistory();
        ReplenishmentRules.RecordPurchase(h, Start);
        Assert.False(ReplenishmentRules.IsDue(h, Start.AddDays(400)));

        h.ExpectedIntervalDays = 30;
        Assert.False(ReplenishmentRules.IsDue(h, Start.AddDays(29)));
        Assert.True(ReplenishmentRules.IsDue(h, Start.AddDays(30)));
    }

    [Fact]
    public void Dismiss_snoozes_for_one_interval_and_purchase_clears_it()
    {
        var h = new ItemHistory { ExpectedIntervalDays = 10 };
        ReplenishmentRules.RecordPurchase(h, Start);
        var now = Start.AddDays(12);
        Assert.True(ReplenishmentRules.IsDue(h, now));

        ReplenishmentRules.Dismiss(h, now);
        Assert.False(ReplenishmentRules.IsDue(h, now.AddDays(9)));
        Assert.True(ReplenishmentRules.IsDue(h, now.AddDays(10)));

        ReplenishmentRules.RecordPurchase(h, now.AddDays(1));
        Assert.Null(h.SuggestionDismissedUntilUtc);
    }
}
