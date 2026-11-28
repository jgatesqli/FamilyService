using FamilyOrganizer.Application.Weather;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Infrastructure.Weather;

/// <summary>
/// Keeps the stored forecast fresh (every 30 minutes, or right away when the location/unit changes).
/// When offline it retries every few minutes and the app keeps showing the last forecast.
/// </summary>
public class WeatherRefreshBackgroundService(IServiceScopeFactory scopes, ILogger<WeatherRefreshBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        DateTime? lastFailureUtc = null;
        using var timer = new PeriodicTimer(Tick);
        do
        {
            if (lastFailureUtc is { } failed && DateTime.UtcNow - failed < RetryAfterFailure) continue;
            try
            {
                using var scope = scopes.CreateScope();
                var weather = scope.ServiceProvider.GetRequiredService<WeatherService>();
                if (await weather.NeedsRefreshAsync(stoppingToken))
                {
                    await weather.RefreshAsync(stoppingToken);
                    lastFailureUtc = null;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastFailureUtc = DateTime.UtcNow;
                logger.LogWarning("Weather refresh failed: {Message}", ex.Message);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
