using FamilyOrganizer.Domain.Audit;
using FamilyOrganizer.Domain.Calendar;
using FamilyOrganizer.Domain.Chores;
using FamilyOrganizer.Domain.Coins;
using FamilyOrganizer.Domain.Meals;
using FamilyOrganizer.Domain.Music;
using FamilyOrganizer.Domain.Pets;
using FamilyOrganizer.Domain.Photos;
using FamilyOrganizer.Domain.Recipes;
using FamilyOrganizer.Domain.Shopping;
using FamilyOrganizer.Domain.Users;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FamilyOrganizer.Infrastructure.Persistence;

internal class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.Property(u => u.Name).HasMaxLength(50);
        b.Property(u => u.Color).HasMaxLength(7);
        b.Property(u => u.Username).HasMaxLength(50);
        b.HasIndex(u => u.Username).IsUnique().HasFilter("\"Username\" IS NOT NULL");
    }
}

internal class DisplayDeviceConfiguration : IEntityTypeConfiguration<DisplayDevice>
{
    public void Configure(EntityTypeBuilder<DisplayDevice> b) => b.HasIndex(d => d.TokenHash).IsUnique();
}

internal class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b)
    {
        b.HasIndex(a => a.TimestampUtc);
        b.HasIndex(a => new { a.EntityType, a.EntityId });
    }
}

internal class CalendarEventConfiguration : IEntityTypeConfiguration<CalendarEvent>
{
    public void Configure(EntityTypeBuilder<CalendarEvent> b)
    {
        b.Property(e => e.Title).HasMaxLength(200);
        b.HasMany(e => e.Members).WithOne().HasForeignKey(m => m.EventId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(e => e.ExternalCalendar).WithMany().HasForeignKey(e => e.ExternalCalendarId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<CalendarEvent>().WithMany().HasForeignKey(e => e.RecurrenceParentId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(e => new { e.Start, e.End });
        b.HasIndex(e => new { e.ExternalCalendarId, e.ExternalUid, e.ExternalRecurrenceId });
    }
}

internal class CalendarEventMemberConfiguration : IEntityTypeConfiguration<CalendarEventMember>
{
    public void Configure(EntityTypeBuilder<CalendarEventMember> b) =>
        b.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
}

internal class ExternalCalendarAccountConfiguration : IEntityTypeConfiguration<ExternalCalendarAccount>
{
    public void Configure(EntityTypeBuilder<ExternalCalendarAccount> b) =>
        b.HasMany(a => a.Calendars).WithOne(c => c.Account).HasForeignKey(c => c.AccountId).OnDelete(DeleteBehavior.Cascade);
}

internal class ExternalCalendarConfiguration : IEntityTypeConfiguration<ExternalCalendar>
{
    public void Configure(EntityTypeBuilder<ExternalCalendar> b) =>
        b.HasOne<User>().WithMany().HasForeignKey(c => c.OwnerUserId).OnDelete(DeleteBehavior.SetNull);
}

internal class ChoreConfiguration : IEntityTypeConfiguration<Chore>
{
    public void Configure(EntityTypeBuilder<Chore> b)
    {
        b.Property(c => c.Title).HasMaxLength(200);
        b.HasOne(c => c.Series).WithMany().HasForeignKey(c => c.SeriesId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(c => c.Activity).WithOne().HasForeignKey(a => a.ChoreId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(c => c.AssigneeUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(c => new { c.AssigneeUserId, c.DueDate });
        b.HasIndex(c => new { c.Status, c.DueDate });
        b.HasIndex(c => new { c.SeriesId, c.DueDate }).IsUnique().HasFilter("\"SeriesId\" IS NOT NULL");
    }
}

internal class ChoreSeriesConfiguration : IEntityTypeConfiguration<ChoreSeries>
{
    public void Configure(EntityTypeBuilder<ChoreSeries> b) =>
        b.HasOne<User>().WithMany().HasForeignKey(s => s.AssigneeUserId).OnDelete(DeleteBehavior.Restrict);
}

internal class CoinTransactionConfiguration : IEntityTypeConfiguration<CoinTransaction>
{
    public void Configure(EntityTypeBuilder<CoinTransaction> b)
    {
        b.Property(t => t.Reason).HasMaxLength(200);
        b.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(t => new { t.UserId, t.CreatedAtUtc });
        // A chore pays out once, even if two parents verify it at the same moment. No FK: the reward
        // stays in the history when the chore is deleted.
        b.HasIndex(t => t.ChoreId).IsUnique().HasFilter("\"ChoreId\" IS NOT NULL");
    }
}

internal class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public void Configure(EntityTypeBuilder<Pet> b)
    {
        b.Property(p => p.Species).HasMaxLength(20);
        b.Property(p => p.Skin).HasMaxLength(20);
        b.Property(p => p.Name).HasMaxLength(30);
        b.HasIndex(p => p.OwnerUserId);
        b.HasOne<User>().WithMany().HasForeignKey(p => p.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PetHabitat>().WithMany().HasForeignKey(p => p.HabitatId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal class PetHabitatConfiguration : IEntityTypeConfiguration<PetHabitat>
{
    public void Configure(EntityTypeBuilder<PetHabitat> b)
    {
        b.Property(h => h.Name).HasMaxLength(30);
        b.Property(h => h.Background).HasMaxLength(20);
        b.HasIndex(h => h.OwnerUserId);
        b.HasOne<User>().WithMany().HasForeignKey(h => h.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal class PetDecorationConfiguration : IEntityTypeConfiguration<PetDecoration>
{
    public void Configure(EntityTypeBuilder<PetDecoration> b)
    {
        b.Property(d => d.ItemId).HasMaxLength(30);
        b.Property(d => d.Lane).HasMaxLength(10);
        b.HasIndex(d => d.OwnerUserId);
        b.HasOne<User>().WithMany().HasForeignKey(d => d.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        // Removing a habitat would put its decorations back in the tray.
        b.HasOne<PetHabitat>().WithMany().HasForeignKey(d => d.HabitatId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal class PetPoopConfiguration : IEntityTypeConfiguration<PetPoop>
{
    public void Configure(EntityTypeBuilder<PetPoop> b)
    {
        // One poop per pet per day.
        b.HasIndex(p => new { p.PetId, p.Date }).IsUnique();
        b.HasIndex(p => p.HabitatId);
        b.HasOne<Pet>().WithMany().HasForeignKey(p => p.PetId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<PetHabitat>().WithMany().HasForeignKey(p => p.HabitatId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class MealConfiguration : IEntityTypeConfiguration<Meal>
{
    public void Configure(EntityTypeBuilder<Meal> b)
    {
        b.HasMany(m => m.Components).WithOne().HasForeignKey(c => c.MealId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(m => m.Date);
    }
}

internal class MealComponentConfiguration : IEntityTypeConfiguration<MealComponent>
{
    public void Configure(EntityTypeBuilder<MealComponent> b) =>
        b.HasOne(c => c.Recipe).WithMany().HasForeignKey(c => c.RecipeId).OnDelete(DeleteBehavior.SetNull);
}

internal class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> b)
    {
        b.Property(r => r.Name).HasMaxLength(200);
        b.HasMany(r => r.Ingredients).WithOne().HasForeignKey(i => i.RecipeId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(r => r.Name);
    }
}

internal class ShoppingItemConfiguration : IEntityTypeConfiguration<ShoppingItem>
{
    public void Configure(EntityTypeBuilder<ShoppingItem> b)
    {
        b.HasOne<ShoppingCategory>().WithMany().HasForeignKey(i => i.CategoryId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(i => i.IsPurchased);
    }
}

internal class ItemHistoryConfiguration : IEntityTypeConfiguration<ItemHistory>
{
    public void Configure(EntityTypeBuilder<ItemHistory> b)
    {
        b.HasIndex(h => h.NormalizedName).IsUnique();
        b.HasOne<ShoppingCategory>().WithMany().HasForeignKey(h => h.CategoryId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> b) => b.HasIndex(p => p.UploadedAtUtc);
}

internal class WatchProfileConfiguration : IEntityTypeConfiguration<WatchProfile>
{
    public void Configure(EntityTypeBuilder<WatchProfile> b)
    {
        // One profile per member, and one shared Family profile (UserId null).
        b.HasIndex(p => p.UserId).IsUnique().AreNullsDistinct(false);
        b.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal class RadioStationConfiguration : IEntityTypeConfiguration<RadioStation>
{
    public void Configure(EntityTypeBuilder<RadioStation> b)
    {
        b.Property(s => s.StationUuid).HasMaxLength(64);
        b.Property(s => s.Name).HasMaxLength(200);
        b.HasIndex(s => s.StationUuid).IsUnique();
    }
}

internal class MediaDownloadConfiguration : IEntityTypeConfiguration<MediaDownload>
{
    public void Configure(EntityTypeBuilder<MediaDownload> b)
    {
        b.Property(d => d.Artist).HasMaxLength(200);
        b.Property(d => d.Identifier).HasMaxLength(200);
        b.Property(d => d.Title).HasMaxLength(300);
        b.HasIndex(d => d.Identifier);
        b.HasIndex(d => new { d.Status, d.CreatedAtUtc });
    }
}
