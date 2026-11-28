namespace FamilyOrganizer.Application.Shopping;

/// <summary>One ingredient line feeding into a generated shopping list.</summary>
public record IngredientLine(string Name, decimal? Quantity, string? Unit, string Source);

/// <summary>A consolidated shopping line (one per name + compatible unit group).</summary>
public record ConsolidatedItem(string Name, string NormalizedName, decimal? Quantity, string? Unit, IReadOnlyList<string> Sources);

/// <summary>
/// Combines ingredient lines with the same (normalized) name. Volumes combine with volumes, weights with
/// weights, unitless counts with counts; unknown units only combine when identical. Lines without a quantity
/// are dropped when the same ingredient also appears with a quantity.
/// </summary>
public static class IngredientConsolidator
{
    public static IReadOnlyList<ConsolidatedItem> Consolidate(IEnumerable<IngredientLine> lines)
    {
        var result = new List<ConsolidatedItem>();

        foreach (var byName in lines.Where(l => !string.IsNullOrWhiteSpace(l.Name)).GroupBy(l => ItemNames.Normalize(l.Name)))
        {
            var all = byName.ToList();
            var displayName = all[0].Name.Trim();
            var withQty = all.Where(l => l.Quantity is > 0).ToList();

            if (withQty.Count == 0)
            {
                result.Add(new ConsolidatedItem(displayName, byName.Key, null, null, Sources(all)));
                continue;
            }

            foreach (var group in withQty.GroupBy(l => GroupKey(l.Unit)))
            {
                var items = group.ToList();
                var dimension = Units.DimensionOf(items[0].Unit);
                decimal quantity;
                string? unit;

                if (dimension is UnitDimension.Volume or UnitDimension.Weight)
                {
                    var total = items.Sum(l => Units.ToBase(l.Quantity!.Value, l.Unit!));
                    var preferMetric = items.All(l => Units.Find(l.Unit)!.IsMetric);
                    (quantity, unit) = Units.FromBase(total, dimension, preferMetric);
                }
                else
                {
                    quantity = Units.Round(items.Sum(l => l.Quantity!.Value));
                    unit = Units.Canonical(items[0].Unit);
                }

                // Sources include quantity-less mentions too, so the reviewer sees every recipe that needs it.
                var sources = Sources(items.Concat(all.Where(l => l.Quantity is not > 0)));
                result.Add(new ConsolidatedItem(displayName, byName.Key, quantity, unit, sources));
            }
        }

        return result.OrderBy(r => r.NormalizedName).ToList();
    }

    private static string GroupKey(string? unit) => Units.DimensionOf(unit) switch
    {
        UnitDimension.Count => "#count",
        UnitDimension.Volume => "#volume",
        UnitDimension.Weight => "#weight",
        _ => Units.Canonical(unit)!,
    };

    private static List<string> Sources(IEnumerable<IngredientLine> lines) =>
        lines.Select(l => l.Source).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
}
