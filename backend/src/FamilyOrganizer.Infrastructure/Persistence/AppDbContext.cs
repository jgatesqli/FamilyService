using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Calendar;
using FamilyOrganizer.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Every Domain entity is mapped; feature-specific keys, indexes and relationships live in
        // IEntityTypeConfiguration classes in this assembly.
        foreach (var type in typeof(Entity).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.IsSubclassOf(typeof(Entity))))
        {
            // Ids are assigned in code (Guid v7). Without this, EF assumes a Guid key is store-generated and
            // treats new children added to a tracked parent's collection as existing rows (UPDATE, not INSERT).
            modelBuilder.Entity(type).Property(nameof(Entity.Id)).ValueGeneratedNever();
        }
        modelBuilder.Entity<CalendarEventMember>().HasKey(m => new { m.EventId, m.UserId });

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Times ending in "Utc" are real instants (timestamptz). Everything else (event start/end,
        // photo taken-at, ...) is household wall-clock time and is stored without a time zone.
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (property.Name.EndsWith("Utc")) continue;
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                    property.SetColumnType("timestamp without time zone");
                else if (property.ClrType == typeof(List<DateTime>))
                    property.SetColumnType("timestamp without time zone[]");
            }
        }
    }
}
