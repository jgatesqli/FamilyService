using FamilyOrganizer.Application.Pets;

namespace FamilyOrganizer.Tests.Pets;

public class PetRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 29);

    [Fact]
    public void Fed_and_watered_today_is_happy_and_content()
    {
        var care = PetRules.Care(Today, Today, Today);
        Assert.Equal(new PetCare(false, false, PetMood.Happy, 0), care);
    }

    [Fact]
    public void Cared_for_yesterday_is_still_happy_but_wants_todays_food_and_water()
    {
        var care = PetRules.Care(Today, Today.AddDays(-1), Today.AddDays(-1));
        Assert.Equal(new PetCare(true, true, PetMood.Happy, 1), care);
    }

    [Theory]
    [InlineData(-2, 0, PetMood.Sad)]
    [InlineData(0, -2, PetMood.Sad)]
    [InlineData(-3, -1, PetMood.VerySad)]
    [InlineData(-5, -5, PetMood.VerySad)]
    public void Missing_whole_days_of_food_or_water_makes_a_pet_sad_then_very_sad(int fedDaysAgo, int wateredDaysAgo, PetMood mood)
    {
        var care = PetRules.Care(Today, Today.AddDays(fedDaysAgo), Today.AddDays(wateredDaysAgo));
        Assert.Equal(mood, care.Mood);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(9, true)]
    public void A_pet_runs_away_after_four_days_without_food_or_water(int daysAgo, bool runsAway)
    {
        var care = PetRules.Care(Today, Today.AddDays(-daysAgo), Today);
        Assert.Equal(daysAgo, care.DaysNeglected);
        Assert.Equal(runsAway, PetRules.RunsAway(care));
    }

    [Fact]
    public void Pets_poop_once_a_day_between_7am_and_11am_at_their_own_time_and_spot()
    {
        var pet = Guid.NewGuid();
        var other = Guid.NewGuid();
        var spots = new HashSet<(TimeOnly, int)>();
        for (var day = 0; day < 60; day++)
        {
            var poop = PetRules.Poop(pet, Today.AddDays(day));
            Assert.InRange(poop.Time, new TimeOnly(7, 0), new TimeOnly(11, 0));
            Assert.InRange(poop.X, 8, 92);
            Assert.Equal(poop, PetRules.Poop(pet, Today.AddDays(day)));
            Assert.NotEqual(poop, PetRules.Poop(other, Today.AddDays(day)));
            spots.Add(poop);
        }
        Assert.True(spots.Count > 50, "A pet's poop should move around from day to day.");
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 8)]
    [InlineData(10, 216)]
    [InlineData(25, 940)]
    [InlineData(50, 2744)]
    [InlineData(100, 7880)]
    public void Level_curve_matches_the_design(int level, int xp) => Assert.Equal(xp, PetRules.XpForLevel(level));

    [Fact]
    public void Level_comes_from_total_xp_and_stops_at_100()
    {
        Assert.Equal(new PetLevel(1, 0, 8), PetRules.Level(0));
        Assert.Equal(new PetLevel(1, 0, 8), PetRules.Level(7));
        Assert.Equal(new PetLevel(2, 8, 22), PetRules.Level(8));
        Assert.Equal(new PetLevel(10, 216, 252), PetRules.Level(240));
        Assert.Equal(new PetLevel(100, 7880, null), PetRules.Level(7880));
        Assert.Equal(new PetLevel(100, 7880, null), PetRules.Level(50_000));
    }

    [Fact]
    public void Plays_earn_xp_three_times_a_day_an_hour_apart()
    {
        var now = new DateTime(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);

        Assert.Equal((0, now), PetRules.Plays(Today, null, 0, null, now));
        // Yesterday's plays don't count, and yesterday's last play long ago doesn't hold anything up.
        Assert.Equal((0, now), PetRules.Plays(Today, Today.AddDays(-1), 3, now.AddHours(-20), now));
        Assert.Equal((1, now.AddMinutes(30)), PetRules.Plays(Today, Today, 1, now.AddMinutes(-30), now));
        Assert.Equal((2, now), PetRules.Plays(Today, Today, 2, now.AddHours(-1), now));
        Assert.Equal((3, (DateTime?)null), PetRules.Plays(Today, Today, 3, now.AddHours(-5), now));
    }
}
