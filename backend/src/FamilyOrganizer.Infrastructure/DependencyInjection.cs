using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Infrastructure.Music;
using FamilyOrganizer.Infrastructure.Persistence;
using FamilyOrganizer.Infrastructure.Watch;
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

        // Watch app: Jellyfin (streams can run for hours, so no client timeout; calls set their own) and the app's
        // own Watch traffic to the internet, through the VPN container's proxy when one is configured.
        var watch = configuration.GetSection("Watch").Get<WatchOptions>() ?? new WatchOptions();
        services.AddSingleton(watch);
        services.AddHttpClient(JellyfinClient.HttpClientName, c => c.Timeout = Timeout.InfiniteTimeSpan);
        // The same for the Music app's radio streams and logos, except redirects are followed (and checked) by hand.
        foreach (var (name, followRedirects) in new[] { (InternetArchiveClient.HttpClientName, true), (RadioBrowserClient.HttpClientName, false) })
        {
            services.AddHttpClient(name, c =>
                {
                    c.Timeout = Timeout.InfiniteTimeSpan;
                    c.DefaultRequestHeaders.UserAgent.ParseAdd("FamilyHub/1.0 (self-hosted family organizer)");
                })
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    Proxy = string.IsNullOrWhiteSpace(watch.HttpProxy) ? null : new System.Net.WebProxy(watch.HttpProxy),
                    UseProxy = !string.IsNullOrWhiteSpace(watch.HttpProxy),
                    AllowAutoRedirect = followRedirects,
                });
        }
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
