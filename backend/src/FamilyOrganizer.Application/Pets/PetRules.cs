namespace FamilyOrganizer.Application.Pets;

public enum PetMood
{
    Happy,
    Sad,
}

public record PetCare(bool Hungry, bool Thirsty, PetMood Mood);

/// <summary>A pet's level, and the total XP where it started and where the next one starts (null at the top level).</summary>
public record PetLevel(int Level, int LevelXp, int? NextLevelXp);

/// <summary>How a pet feels, from when it was last fed and watered (household dates).</summary>
public static class PetRules
{
    /// <summary>
    /// A pet wants food and water every day. Still waiting for today's is just hungry/thirsty; a pet that
    /// went a whole day without either is sad until it gets both.
    /// </summary>
    public static PetCare Care(DateOnly today, DateOnly lastFed, DateOnly lastWatered)
    {
        var hungry = lastFed < today;
        var thirsty = lastWatered < today;
        var missedADay = lastFed < today.AddDays(-1) || lastWatered < today.AddDays(-1);
        return new PetCare(hungry, thirsty, missedADay ? PetMood.Sad : PetMood.Happy);
    }

    private static readonly TimeOnly PoopDayStart = new(7, 0);
    private static readonly TimeOnly PoopDayEnd = new(21, 0);

    /// <summary>
    /// When and where a pet poops on a given day: once, at a random time between 7am and 9pm and a random spot
    /// (8-92% across the yard). Derived from the pet and the date, so it's the same on every request, differs
    /// from pet to pet and day to day, and nothing needs to be stored until it's scooped.
    /// </summary>
    public static (TimeOnly Time, int X) Poop(Guid petId, DateOnly date)
    {
        var bytes = petId.ToByteArray();
        var random = new Random(BitConverter.ToInt32(bytes, 0) ^ BitConverter.ToInt32(bytes, 12) ^ (date.DayNumber * 7919));
        var time = PoopDayStart.AddMinutes(random.NextDouble() * (PoopDayEnd - PoopDayStart).TotalMinutes);
        return (time, 8 + random.Next(85));
    }

    /// <summary>Today's poops (by index) that have appeared and haven't been scooped yet.</summary>
    public static IReadOnlyList<int> VisiblePoops(IReadOnlyList<TimeOnly> times, DateTime now, DateTime adopted, int scoopedMask)
    {
        var today = DateOnly.FromDateTime(now);
        return times
            .Select((time, i) => (At: today.ToDateTime(time), Index: i))
            .Where(p => p.At <= now && p.At >= adopted && (scoopedMask & (1 << p.Index)) == 0)
            .Select(p => p.Index)
            .ToList();
    }

    /// <summary>When the next poop appears today (household time), or null if there are no more today.</summary>
    public static DateTime? NextPoop(IReadOnlyList<TimeOnly> times, DateTime now, DateTime adopted)
    {
        var today = DateOnly.FromDateTime(now);
        return times.Select(t => today.ToDateTime(t)).Where(at => at > now && at >= adopted).Order().Cast<DateTime?>().FirstOrDefault();
    }

    /// <summary>Total XP needed to reach a level: 8 x (level - 1)^1.5, so early levels come quickly and 100 takes about 3 months of good care.</summary>
    public static int XpForLevel(int level) => (int)Math.Floor(8 * Math.Pow(Math.Max(level, 1) - 1, 1.5));

    /// <summary>The level for a pet's total XP. XP past the top level still counts, so the cap can be raised later.</summary>
    public static PetLevel Level(int xp)
    {
        var level = 1;
        while (level < PetCatalog.MaxLevel && XpForLevel(level + 1) <= xp) level++;
        return new PetLevel(level, XpForLevel(level), level < PetCatalog.MaxLevel ? XpForLevel(level + 1) : null);
    }

    /// <summary>
    /// How many of today's XP plays have been used (0 if the last play was on an earlier day), and when the next one
    /// can earn XP: now if it's free, after the gap since the last play, or null when today's are used up.
    /// </summary>
    public static (int Used, DateTime? NextXpAtUtc) Plays(DateOnly today, DateOnly? playsOn, int playsToday, DateTime? lastPlayAtUtc, DateTime nowUtc)
    {
        var used = playsOn == today ? playsToday : 0;
        if (used >= PetCatalog.PlaysPerDay) return (used, null);
        var next = lastPlayAtUtc is { } last && last + PetCatalog.PlayGap > nowUtc ? last + PetCatalog.PlayGap : nowUtc;
        return (used, next);
    }
}
