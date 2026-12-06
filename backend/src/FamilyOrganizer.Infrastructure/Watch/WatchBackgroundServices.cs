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
/// Downloads queued Internet Archive films and albums into the Movies and Music libraries, one at a time. Files
/// are written as "*.part" and renamed when complete, so Jellyfin never picks up half a file. A failed or cancelled
/// album is removed again; interrupted downloads start over.
/// </summary>
public class MediaDownloadBackgroundService(
    IServiceScopeFactory scopes,
    IInternetArchive archive,
    WatchOptions options,
    MediaDownloadSignal signal,
    IChangeNotifier notifier,
    ILogger<MediaDownloadBackgroundService> logger) : BackgroundService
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
        foreach (var d in await db.Set<MediaDownload>().Where(d => d.Status == MediaDownloadStatus.Downloading).ToListAsync(ct))
        {
            d.Status = MediaDownloadStatus.Queued;
            d.DownloadedBytes = 0;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<Guid?> NextQueuedAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        return await db.Set<MediaDownload>().Where(d => d.Status == MediaDownloadStatus.Queued)
            .OrderBy(d => d.CreatedAtUtc).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct);
    }

    private async Task DownloadAsync(Guid id, CancellationToken stoppingToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var download = await db.Set<MediaDownload>().FirstAsync(d => d.Id == id, stoppingToken);
        download.Status = MediaDownloadStatus.Downloading;
        download.DownloadedBytes = 0;
        download.Error = null;
        await db.SaveChangesAsync(stoppingToken);
        await notifier.NotifyAsync(ChangeTopics.Watch);

        var plan = MediaDownloadPaths.Plan(download);
        var written = new List<string>();
        string? part = null;

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        try
        {
            var lastReport = DateTime.UtcNow;
            foreach (var (fileName, relative) in plan.Files)
            {
                var target = Path.Combine(options.MediaPath, relative);
                part = target + ".part";
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);

                await using (var source = await archive.OpenFileAsync(download.Identifier, fileName, null, cancel.Token))
                await using (var file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
                {
                    if (plan.Files.Count == 1 && source.Length is { } length) download.SizeBytes = length;
                    var buffer = new byte[1 << 16];
                    int read;
                    while ((read = await source.Stream.ReadAsync(buffer, cancel.Token)) > 0)
                    {
                        await file.WriteAsync(buffer.AsMemory(0, read), cancel.Token);
                        download.DownloadedBytes += read;
                        if (DateTime.UtcNow - lastReport < ProgressInterval) continue;
                        lastReport = DateTime.UtcNow;

                        // A parent may have cancelled meanwhile.
                        var current = await db.Set<MediaDownload>().AsNoTracking().Where(d => d.Id == id).Select(d => d.Status).FirstOrDefaultAsync(cancel.Token);
                        if (current == MediaDownloadStatus.Cancelled) await cancel.CancelAsync();
                        await db.SaveChangesAsync(cancel.Token);
                        await notifier.NotifyAsync(ChangeTopics.Watch);
                    }
                }

                File.Move(part, target, overwrite: true);
                written.Add(target);
                part = null;
            }

            download.Status = MediaDownloadStatus.Done;
            download.RelativePath = plan.RelativePath;
            download.CompletedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(stoppingToken);
            logger.LogInformation("Downloaded {Title} to {Path}", download.Title, plan.RelativePath);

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
            CleanUp(part, written, plan);
            db.Set<MediaDownload>().Entry(download).State = EntityState.Detached;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CleanUp(part, written, plan);
            logger.LogWarning("Download of {Title} failed: {Message}", download.Title, ex.Message);
            download.Status = MediaDownloadStatus.Failed;
            download.Error = ex is UnauthorizedAccessException
                ? "The app can't write to the media folder. See docs/watch.md (media folder permissions)."
                : ex.Message.Length > 300 ? ex.Message[..300] : ex.Message;
            await db.SaveChangesAsync(stoppingToken);
        }
        await notifier.NotifyAsync(ChangeTopics.Watch);
    }

    /// <summary>Removes a half-done download: the partial file, any finished tracks, and folders left empty.</summary>
    private void CleanUp(string? part, List<string> written, MediaDownloadPlan plan)
    {
        if (part is not null) TryDelete(part);
        foreach (var file in written) TryDelete(file);
        foreach (var (_, relative) in plan.Files)
        {
            // Album folder, then the artist folder if this was their only album.
            var folder = Path.GetDirectoryName(Path.Combine(options.MediaPath, relative));
            for (var i = 0; i < 2 && folder is not null; i++, folder = Path.GetDirectoryName(folder))
            {
                if (Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) is var full
                    && (full == Path.GetFullPath(Path.Combine(options.MediaPath, "Movies")).TrimEnd(Path.DirectorySeparatorChar)
                        || full == Path.GetFullPath(Path.Combine(options.MediaPath, "Music")).TrimEnd(Path.DirectorySeparatorChar)))
                    break;
                TryDeleteEmptyFolder(folder);
            }
        }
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
