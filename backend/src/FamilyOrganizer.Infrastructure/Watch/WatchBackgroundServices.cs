using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Infrastructure.Watch;

/// <summary>
/// Sets Jellyfin up once it's reachable and keeps it in line with the app: every 30 seconds until it's ready,
/// then every 10 minutes (which also notices when it stops).
/// </summary>
public class WatchSetupBackgroundService(IServiceScopeFactory scopes, WatchState state, IChangeNotifier notifier) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var before = state.State;
            using (var scope = scopes.CreateScope())
                await scope.ServiceProvider.GetRequiredService<WatchSetupService>().EnsureAsync(stoppingToken);
            if (state.State != before) await notifier.NotifyAsync(ChangeTopics.Watch);
            if (state.State == WatchServerState.Disabled) return;
            await Task.Delay(state.State == WatchServerState.Ready ? TimeSpan.FromMinutes(10) : TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}

/// <summary>
/// Downloads queued public-domain films into the Movies library, one at a time. Files are written as "*.part"
/// and renamed when complete, so Jellyfin never picks up half a movie. Interrupted downloads start over.
/// </summary>
public class MovieDownloadBackgroundService(
    IServiceScopeFactory scopes,
    IInternetArchive archive,
    WatchOptions options,
    MovieDownloadSignal signal,
    IChangeNotifier notifier,
    ILogger<MovieDownloadBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        await ResetInterruptedAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var id = await NextQueuedAsync(stoppingToken);
            if (id is null)
            {
                await signal.WaitAsync(TimeSpan.FromMinutes(1), stoppingToken);
                continue;
            }
            await DownloadAsync(id.Value, stoppingToken);
        }
    }

    private async Task ResetInterruptedAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        foreach (var d in await db.Set<MovieDownload>().Where(d => d.Status == MovieDownloadStatus.Downloading).ToListAsync(ct))
        {
            d.Status = MovieDownloadStatus.Queued;
            d.DownloadedBytes = 0;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<Guid?> NextQueuedAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        return await db.Set<MovieDownload>().Where(d => d.Status == MovieDownloadStatus.Queued)
            .OrderBy(d => d.CreatedAtUtc).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct);
    }

    private async Task DownloadAsync(Guid id, CancellationToken stoppingToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var download = await db.Set<MovieDownload>().FirstAsync(d => d.Id == id, stoppingToken);
        download.Status = MovieDownloadStatus.Downloading;
        download.DownloadedBytes = 0;
        download.Error = null;
        await db.SaveChangesAsync(stoppingToken);
        await notifier.NotifyAsync(ChangeTopics.Watch);

        var folder = FreeMovieRules.FolderName(download.Title, download.Year);
        var relative = Path.Combine("Movies", folder, folder + Path.GetExtension(download.FileName).ToLowerInvariant());
        var target = Path.Combine(options.MediaPath, relative);
        var part = target + ".part";

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var (source, length) = await archive.OpenFileAsync(download.Identifier, download.FileName, cancel.Token);
            download.SizeBytes = length ?? download.SizeBytes;

            await using (source)
            await using (var file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
            {
                var buffer = new byte[1 << 16];
                var lastReport = DateTime.UtcNow;
                int read;
                while ((read = await source.ReadAsync(buffer, cancel.Token)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), cancel.Token);
                    download.DownloadedBytes += read;
                    if (DateTime.UtcNow - lastReport < ProgressInterval) continue;
                    lastReport = DateTime.UtcNow;

                    // A parent may have cancelled meanwhile.
                    var current = await db.Set<MovieDownload>().AsNoTracking().Where(d => d.Id == id).Select(d => d.Status).FirstOrDefaultAsync(cancel.Token);
                    if (current == MovieDownloadStatus.Cancelled) await cancel.CancelAsync();
                    await db.SaveChangesAsync(cancel.Token);
                    await notifier.NotifyAsync(ChangeTopics.Watch);
                }
            }

            File.Move(part, target, overwrite: true);
            download.Status = MovieDownloadStatus.Done;
            download.RelativePath = relative.Replace('\\', '/');
            download.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(stoppingToken);
            logger.LogInformation("Downloaded {Title} to {Path}", download.Title, relative);

            try
            {
                await scope.ServiceProvider.GetRequiredService<WatchSetupService>().RescanLibrariesAsync(stoppingToken);
            }
            catch (AppException ex)
            {
                logger.LogWarning("Couldn't ask Jellyfin to rescan: {Message}", ex.Message);
            }
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            TryDelete(part);
            TryDeleteEmptyFolder(Path.GetDirectoryName(target)!);
            db.Set<MovieDownload>().Entry(download).State = EntityState.Detached;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            TryDelete(part);
            TryDeleteEmptyFolder(Path.GetDirectoryName(target)!);
            logger.LogWarning("Download of {Title} failed: {Message}", download.Title, ex.Message);
            download.Status = MovieDownloadStatus.Failed;
            download.Error = ex is UnauthorizedAccessException
                ? "The app can't write to the media folder. See docs/watch.md (media folder permissions)."
                : ex.Message.Length > 300 ? ex.Message[..300] : ex.Message;
            await db.SaveChangesAsync(stoppingToken);
        }
        await notifier.NotifyAsync(ChangeTopics.Watch);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteEmptyFolder(string path)
    {
        try
        {
            if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
