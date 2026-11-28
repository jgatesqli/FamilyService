using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FamilyOrganizer.Infrastructure.Persistence;

/// <summary>Used by `dotnet ef migrations add`; no database connection is needed to create migrations.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=family_organizer;Username=postgres;Password=postgres")
            .Options);
}
