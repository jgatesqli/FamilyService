using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Pets;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Pets;

/// <summary>
/// What happens to pets on their own, run every few minutes by a background job: each pet poops once a day at its
/// own time, and a pet without food or water for too long runs away.
/// </summary>
[Service]
public class PetUpkeep(IAppDbContext db, IHouseholdClock clock, PetService pets, IAuditLog audit)
{
    /// <summary>Returns true if anything changed (the caller announces it). Saves.</summary>
    public async Task<bool> RunAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var now = clock.Now;
        var active = await db.Set<Pet>().Where(p => p.Status == PetStatus.Active).ToListAsync(ct);
        var pooped = (await db.Set<PetPoop>().Where(p => p.Date == today).Select(p => p.PetId).ToListAsync(ct)).ToHashSet();
        var changed = false;

        foreach (var pet in active)
        {
            var care = pets.CareOf(pet);
            if (PetRules.RunsAway(care))
            {
                (pet.Status, pet.RanAwayAtUtc) = (PetStatus.RanAway, clock.UtcNow);
                await audit.RecordAsync("pet.ran-away", "Pet", pet.Id, $"{pet.Name} ran away after {care.DaysNeglected} days without food or water", ct);
                changed = true;
                continue;
            }

            var poop = PetRules.Poop(pet.Id, today);
            var at = today.ToDateTime(poop.Time);
            if (at > now || at < clock.ToLocal(pet.AdoptedAtUtc) || pooped.Contains(pet.Id)) continue;
            db.Set<PetPoop>().Add(new PetPoop { HabitatId = pet.HabitatId, PetId = pet.Id, Date = today, X = poop.X, AppearedAtUtc = clock.ToUtc(at) });
            changed = true;
        }

        if (changed) await db.SaveChangesAsync(ct);
        return changed;
    }
}
