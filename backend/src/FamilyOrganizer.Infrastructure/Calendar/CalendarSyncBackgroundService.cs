using FamilyOrganizer.Application.Calendar;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Households;
using FamilyOrganizer.Domain.Calendar;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Infrastructure.Calendar;

/// <summary>Imports external calendars every household.CalendarSyncMinutes.</summary>
public class CalendarSyncBackgroundService(IServiceScopeFactory scopes, HouseholdCache household, ILogger<CalendarSyncBackgroundService> logger)
    : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        using var timer = new PeriodicTimer(Tick);
        do
        {
            try
            {
                await SyncDueAccountsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Calendar sync cycle failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SyncDueAccountsAsync(CancellationToken ct)
    {
        var h = household.Current;
        if (h is null) return;

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var dueBefore = DateTime.UtcNow.AddMinutes(-Math.Max(5, h.CalendarSyncMinutes));
        var due = await db.Set<ExternalCalendarAccount>().AsNoTracking()
            .Where(a => a.Enabled && (a.LastSyncAtUtc == null || a.LastSyncAtUtc < dueBefore))
            .Select(a => a.Id)
            .ToListAsync(ct);

        foreach (var id in due)
        {
            // A fresh scope per account keeps one failure from poisoning the change tracker of the next.
            using var accountScope = scopes.CreateScope();
            try
            {
                await accountScope.ServiceProvider.GetRequiredService<CalendarSyncService>().SyncAccountAsync(id, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Calendar sync failed for account {AccountId}", id);
            }
        }
    }
}
