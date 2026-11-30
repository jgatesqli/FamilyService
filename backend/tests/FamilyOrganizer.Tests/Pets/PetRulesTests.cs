using FamilyOrganizer.Application.Pets;

namespace FamilyOrganizer.Tests.Pets;

public class PetRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 29);

    [Fact]
    public void Fed_and_watered_today_is_happy_and_content()
    {
        var care = PetRules.Care(Today, Today, Today);
        Assert.Equal(new PetCare(false, false, PetMood.Happy), care);
    }

    [Fact]
    public void Cared_for_yesterday_is_still_happy_but_wants_todays_food_and_water()
    {
        var care = PetRules.Care(Today, Today.AddDays(-1), Today.AddDays(-1));
        Assert.Equal(new PetCare(true, true, PetMood.Happy), care);
    }

    [Theory]
    [InlineData(-2, 0)]
    [InlineData(0, -2)]
    [InlineData(-5, -5)]
    public void Missing_a_whole_day_of_food_or_water_makes_a_pet_sad(int fedDaysAgo, int wateredDaysAgo)
    {
        var care = PetRules.Care(Today, Today.AddDays(fedDaysAgo), Today.AddDays(wateredDaysAgo));
        Assert.Equal(PetMood.Sad, care.Mood);
    }

    [Fact]
    public void Pets_poop_three_to_five_times_a_day_between_7am_and_9pm_the_same_way_every_time()
    {
        var pet = Guid.NewGuid();
        for (var day = 0; day < 60; day++)
        {
            var times = PetRules.PoopTimes(pet, Today.AddDays(day));
            Assert.InRange(times.Count, 3, 5);
            Assert.All(times, t => Assert.InRange(t, new TimeOnly(7, 0), new TimeOnly(21, 0)));
            Assert.Equal(times.Order(), times);
            Assert.Equal(times, PetRules.PoopTimes(pet, Today.AddDays(day)));
        }
    }

    [Fact]
    public void Only_poops_that_have_happened_since_adoption_and_are_not_scooped_are_visible()
    {
        TimeOnly[] times = [new(8, 0), new(12, 0), new(16, 0)];
        var now = Today.ToDateTime(new TimeOnly(13, 0));

        Assert.Equal([0, 1], PetRules.VisiblePoops(times, now, adopted: Today.ToDateTime(new TimeOnly(6, 0)), scoopedMask: 0));
        Assert.Equal([1], PetRules.VisiblePoops(times, now, adopted: Today.ToDateTime(new TimeOnly(6, 0)), scoopedMask: 0b001));
        Assert.Equal([1], PetRules.VisiblePoops(times, now, adopted: Today.ToDateTime(new TimeOnly(10, 0)), scoopedMask: 0));
        Assert.Equal(Today.ToDateTime(new TimeOnly(16, 0)), PetRules.NextPoop(times, now, adopted: Today.ToDateTime(new TimeOnly(6, 0))));
        Assert.Null(PetRules.NextPoop(times, Today.ToDateTime(new TimeOnly(17, 0)), adopted: Today.ToDateTime(new TimeOnly(6, 0))));
    }
}
