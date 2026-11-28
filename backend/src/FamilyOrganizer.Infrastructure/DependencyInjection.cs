using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FamilyOrganizer.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        var storage = configuration.GetSection("Storage").Get<StorageOptions>() ?? new StorageOptions();
        storage.DataPath = Path.GetFullPath(storage.DataPath);
        Directory.CreateDirectory(storage.PhotosPath);
        Directory.CreateDirectory(storage.RecipePhotosPath);
        Directory.CreateDirectory(storage.KeysPath);
        services.AddSingleton(storage);

        services.AddDataProtection()
            .SetApplicationName("FamilyOrganizer")
            .PersistKeysToFileSystem(new DirectoryInfo(storage.KeysPath));

        services.AddHttpClient();
        services.AddAttributedServices(typeof(DependencyInjection).Assembly);

        // Background jobs (weather refresh, calendar sync, chore generation, ...) are picked up automatically.
        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(BackgroundService).IsAssignableFrom(t)))
            services.AddSingleton(typeof(IHostedService), type);

        return services;
    }

    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }
}
