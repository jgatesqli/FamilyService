using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Pets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Infrastructure.Pets;

/// <summary>Runs <see cref="PetUpkeep"/> (poops appear, neglected pets run away) at startup and every few minutes.</summary>
public class PetCareService(IServiceScopeFactory scopeFactory, ILogger<PetCareService> logger) : BackgroundService
{
    // Often enough that a poop shows up close to its time.
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let migrations and startup finish first.
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                if (await scope.ServiceProvider.GetRequiredService<PetUpkeep>().RunAsync(stoppingToken))
                    await scope.ServiceProvider.GetRequiredService<IChangeNotifier>().NotifyAsync(ChangeTopics.Pets);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A pet released mid-run, for example; the next run catches up.
                logger.LogWarning(ex, "Pet upkeep failed");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
