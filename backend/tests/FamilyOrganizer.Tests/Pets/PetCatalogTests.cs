using FamilyOrganizer.Application.Pets;

namespace FamilyOrganizer.Tests.Pets;

public class PetCatalogTests
{
    [Fact]
    public void Every_species_has_a_price_and_at_least_one_skin()
    {
        Assert.Equal(PetCatalog.Species.Keys.Order(), PetCatalog.Skins.Keys.Order());
        Assert.All(PetCatalog.Species.Values, s => Assert.True(s.Price > 0));
        Assert.All(PetCatalog.Skins.Values, skins => Assert.NotEmpty(skins));
        Assert.All(PetCatalog.Skins.Values, skins => Assert.Equal(skins.Length, skins.Distinct().Count()));
    }
}
