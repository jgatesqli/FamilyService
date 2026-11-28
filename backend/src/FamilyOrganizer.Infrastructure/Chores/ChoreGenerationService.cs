using FamilyOrganizer.Application.Chores;
using FamilyOrganizer.Application.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Infrastructure.Chores;

/// <summary>Keeps recurring chores generated <see cref="ChoreGenerator.DaysAhead"/> days ahead: at startup, then hourly.</summary>
public class ChoreGenerationService(IServiceScopeFactory scopeFactory, ILogger<ChoreGenerationService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let migrations and startup finish first.
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var generator = scope.ServiceProvider.GetRequiredService<ChoreGenerator>();
                var created = await generator.GenerateAllAsync(stoppingToken);
                if (created > 0)
                {
                    logger.LogInformation("Generated {Count} recurring chore instances", created);
                    await scope.ServiceProvider.GetRequiredService<IChangeNotifier>().NotifyAsync(ChangeTopics.Chores);
                }
            }
            catch (DbUpdateException ex)
            {
                // A request generated the same instances concurrently; the next run catches up.
                logger.LogDebug(ex, "Chore generation conflicted with a concurrent update");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Chore generation failed");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
