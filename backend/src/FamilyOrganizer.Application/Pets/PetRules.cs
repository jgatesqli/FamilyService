namespace FamilyOrganizer.Application.Pets;

public enum PetMood
{
    Happy,
    Sad,
}

public record PetCare(bool Hungry, bool Thirsty, PetMood Mood);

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
    /// When a pet poops on a given day: 3-5 times spread between 7am and 9pm. Derived from the pet and the
    /// date, so it's the same on every request and nothing needs to be stored until a poop is scooped.
    /// </summary>
    public static IReadOnlyList<TimeOnly> PoopTimes(Guid petId, DateOnly date)
    {
        var bytes = petId.ToByteArray();
        var random = new Random(BitConverter.ToInt32(bytes, 0) ^ BitConverter.ToInt32(bytes, 12) ^ (date.DayNumber * 7919));
        var count = 3 + random.Next(3);
        var slot = (PoopDayEnd - PoopDayStart).TotalMinutes / count;
        // One poop somewhere in each slot of the day, so they don't all land at once.
        return Enumerable.Range(0, count)
            .Select(i => PoopDayStart.AddMinutes(slot * i + random.NextDouble() * slot * 0.8))
            .ToList();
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
}
