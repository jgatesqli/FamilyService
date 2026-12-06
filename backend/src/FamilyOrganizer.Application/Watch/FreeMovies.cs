using System.Text.RegularExpressions;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Watch;

public record ArchiveSearchResult(int Total, IReadOnlyList<ArchiveDoc> Docs);

public record ArchiveDoc(string Identifier, string Title, string? Creator, int? Year, string? Description, long Downloads);

/// <summary>A file in an Archive item. Title/Track/Creator/Album are the audio tags the Archive lists for music files.</summary>
public record ArchiveFile(
    string Name,
    string Format,
    long? Size,
    double? LengthSeconds,
    int? Height,
    string? Title = null,
    string? Track = null,
    string? Creator = null,
    string? Album = null);

public record ArchiveItem(
    string Identifier,
    string Title,
    string? Creator,
    int? Year,
    string? Description,
    string? LicenseUrl,
    bool IsDark,
    IReadOnlyList<string> Collections,
    IReadOnlyList<ArchiveFile> Files)
{
    /// <summary>Artists who allow streaming but not downloading (e.g. Grateful Dead soundboards) are in "stream_only".</summary>
    public bool StreamOnly => Collections.Contains("stream_only", StringComparer.OrdinalIgnoreCase);
}

/// <summary>An open file from the Archive, for streaming (Range requests pass through) or downloading.</summary>
public record ArchiveFileStream(Stream Stream, int StatusCode, string ContentType, long? Length, string? ContentRange) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Stream.DisposeAsync();
}

/// <summary>The Internet Archive (archive.org): search, item details and files.</summary>
public interface IInternetArchive
{
    /// <summary>Searches with a base query (collection and media type) plus the viewer's words, most downloaded first when there are none.</summary>
    Task<ArchiveSearchResult> SearchAsync(string baseQuery, string? search, int page, int rows, CancellationToken ct);
    Task<ArchiveItem?> GetItemAsync(string identifier, CancellationToken ct);

    /// <summary>The item's thumbnail image, or null if it has none.</summary>
    Task<(Stream Stream, string ContentType)?> OpenThumbnailAsync(string identifier, CancellationToken ct);

    /// <summary>Opens a file, optionally from a byte range ("bytes=100-").</summary>
    Task<ArchiveFileStream> OpenFileAsync(string identifier, string fileName, string? range, CancellationToken ct);
}

public record FreeMovieDto(
    string Identifier,
    string Title,
    int? Year,
    string? Description,
    long Downloads,
    string ThumbUrl,
    MediaDownloadStatus? Status);

public record FreeMoviePageDto(IReadOnlyList<FreeMovieDto> Items, int Total, int Page);

public record FreeMovieDetailDto(
    FreeMovieDto Movie,
    string? LicenseUrl,
    string PageUrl,
    string? FileName,
    long? SizeBytes,
    int? RuntimeMinutes,
    int? Height);

public record MediaDownloadDto(
    Guid Id,
    MediaDownloadKind Kind,
    string Identifier,
    string Title,
    string? Artist,
    int? Year,
    MediaDownloadStatus Status,
    long DownloadedBytes,
    long? SizeBytes,
    string? Error,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc);

/// <summary>Rules for Internet Archive downloads (pure, unit-tested).</summary>
public static partial class FreeMovieRules
{
    /// <summary>Public-domain and freely licensed feature films. Kids browse this, so adult-tagged items are left out.</summary>
    public const string Query = "collection:feature_films AND mediatype:movies AND NOT " + FamilyFilter;

    /// <summary>
    /// Leaves out what the Archive tags as adult or exploitation (1930s "sex hygiene" films, stag reels, ...). Uploaders
    /// tag inconsistently, so this is a filter, not a guarantee.
    /// </summary>
    public const string FamilyFilter = "(subject:(sex OR sexploitation OR exploitation OR nudity OR nude OR erotic OR erotica OR adult OR stag OR burlesque) OR title:(sex OR nude))";

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$")]
    private static partial Regex IdentifierPattern();

    public static bool IsValidIdentifier(string? id) => id is not null && IdentifierPattern().IsMatch(id);

    /// <summary>
    /// The best file to download: an H.264 MP4 (plays directly in browsers). The full-quality "h.264" derivative
    /// beats the small "512Kb MPEG4" one, then the highest resolution wins.
    /// </summary>
    public static ArchiveFile? PickPlayableFile(IEnumerable<ArchiveFile> files) =>
        files
            .Where(f => f.Name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) && !f.Name.Contains('/'))
            .Select(f => (File: f, Rank: f.Format switch
            {
                "h.264" or "h.264 HD" => 3,
                "h.264 IA" or "MPEG4" => 2,
                "512Kb MPEG4" => 1,
                _ => 0,
            }))
            .Where(x => x.Rank > 0)
            .OrderByDescending(x => x.Rank)
            .ThenByDescending(x => x.File.Height ?? 0)
            .ThenByDescending(x => x.File.Size ?? 0)
            .Select(x => x.File)
            .FirstOrDefault();

    /// <summary>"The General", 1926 -> "The General (1926)": Jellyfin's naming, safe on every file system.</summary>
    public static string FolderName(string title, int? year)
    {
        var clean = SafeName(title, 120);
        return year is null ? clean : $"{clean} ({year})";
    }

    /// <summary>A file or folder name that's valid on every file system.</summary>
    public static string SafeName(string text, int max)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).ToHashSet();
        var clean = new string(text.Select(c => invalid.Contains(c) || char.IsControl(c) ? ' ' : c).ToArray());
        clean = Regex.Replace(clean, @"\s+", " ").Trim().TrimEnd('.');
        if (clean.Length > max) clean = clean[..max].Trim();
        return clean.Length == 0 ? "Untitled" : clean;
    }

    [GeneratedRegex(@"(?<![0-9])(18[89][0-9]|19[0-9]{2}|20[0-2][0-9])(?![0-9])")]
    private static partial Regex YearPattern();

    /// <summary>Many items have no year field but carry one in the title or identifier ("his-girl-friday-1940_202507").</summary>
    public static int? GuessYear(params string?[] texts) =>
        texts.Select(t => t is null ? null : YearPattern().Match(t)).FirstOrDefault(m => m is { Success: true }) is { } m ? int.Parse(m.Value) : null;

    /// <summary>Descriptions often contain HTML.</summary>
    public static string? PlainText(string? html, int max = 600)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;
        var text = Regex.Replace(html, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length <= max ? text : text[..max].TrimEnd() + "…";
    }
}

/// <summary>Wakes the download worker when something is queued.</summary>
[Service(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Singleton)]
public class MediaDownloadSignal
{
    private readonly SemaphoreSlim _signal = new(0);

    public void Wake() => _signal.Release();

    public Task WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);
}

/// <summary>The shared queue of Internet Archive downloads (movies and music).</summary>
[Service]
public class MediaDownloadService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditLog audit,
    IChangeNotifier notifier,
    MediaDownloadSignal signal)
{
    public async Task<IReadOnlyList<MediaDownloadDto>> ListAsync(MediaDownloadKind? kind, CancellationToken ct)
    {
        var query = db.Set<MediaDownload>().AsNoTracking();
        if (kind is { } k) query = query.Where(d => d.Kind == k);
        var list = await query.OrderByDescending(d => d.CreatedAtUtc).Take(50).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    /// <summary>Adds a download to the queue (the caller has checked the parent and the item).</summary>
    public async Task<MediaDownloadDto> QueueAsync(MediaDownload download, CancellationToken ct)
    {
        var active = await db.Set<MediaDownload>().AnyAsync(d => d.Identifier == download.Identifier
            && (d.Status == MediaDownloadStatus.Queued || d.Status == MediaDownloadStatus.Downloading || d.Status == MediaDownloadStatus.Done), ct);
        if (active) throw new ConflictException("That's already in the library or on its way.");

        download.Status = MediaDownloadStatus.Queued;
        if (download.Title.Length > 300) download.Title = download.Title[..300];
        db.Set<MediaDownload>().Add(download);
        var library = download.Kind == MediaDownloadKind.Movie ? "movie" : "music";
        await audit.RecordAsync("media.download-queued", "MediaDownload", download.Id, $"Added \"{download.Title}\" to the {library} library", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Watch);
        signal.Wake();
        return ToDto(download);
    }

    /// <summary>Stops a queued or running download, or forgets a finished/failed one (the files stay in the library).</summary>
    public async Task CancelAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var download = await db.Set<MediaDownload>().FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException();
        if (download.Status is MediaDownloadStatus.Queued or MediaDownloadStatus.Downloading)
        {
            download.Status = MediaDownloadStatus.Cancelled;
            await audit.RecordAsync("media.download-cancelled", "MediaDownload", download.Id, $"Cancelled download of \"{download.Title}\"", ct);
        }
        else
        {
            db.Set<MediaDownload>().Remove(download);
        }
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Watch);
    }

    /// <summary>Download state per Archive identifier (latest wins; cancelled ones don't count).</summary>
    public async Task<Dictionary<string, MediaDownloadStatus>> StatusesAsync(List<string> ids, CancellationToken ct)
    {
        var rows = await db.Set<MediaDownload>().AsNoTracking()
            .Where(d => ids.Contains(d.Identifier) && d.Status != MediaDownloadStatus.Cancelled)
            .OrderBy(d => d.CreatedAtUtc)
            .Select(d => new { d.Identifier, d.Status })
            .ToListAsync(ct);
        var map = new Dictionary<string, MediaDownloadStatus>();
        foreach (var r in rows) map[r.Identifier] = r.Status;
        return map;
    }

    public static MediaDownloadDto ToDto(MediaDownload d) =>
        new(d.Id, d.Kind, d.Identifier, d.Title, d.Artist, d.Year, d.Status, d.DownloadedBytes, d.SizeBytes, d.Error, d.CreatedAtUtc, d.CompletedAtUtc);
}

/// <summary>
/// Browse public-domain films on the Internet Archive and copy them into the Movies library. Anyone can browse;
/// parents choose what gets downloaded.
/// </summary>
[Service]
public class FreeMovieService(ICurrentUser currentUser, IInternetArchive archive, MediaDownloadService downloads, WatchState state)
{
    private const int PageSize = 24;

    public async Task<FreeMoviePageDto> SearchAsync(string? search, int page, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 400);
        var result = await archive.SearchAsync(FreeMovieRules.Query, search, page, PageSize, ct);
        var statuses = await downloads.StatusesAsync(result.Docs.Select(d => d.Identifier).ToList(), ct);
        return new FreeMoviePageDto(result.Docs.Select(d => ToDto(d, statuses)).ToList(), result.Total, page);
    }

    public async Task<FreeMovieDetailDto> GetAsync(string identifier, CancellationToken ct)
    {
        var item = await GetItemAsync(archive, identifier, ct);
        var file = FreeMovieRules.PickPlayableFile(item.Files);
        var statuses = await downloads.StatusesAsync([identifier], ct);
        var doc = new ArchiveDoc(item.Identifier, item.Title, item.Creator, item.Year, FreeMovieRules.PlainText(item.Description, 2000), 0);
        return new FreeMovieDetailDto(
            ToDto(doc, statuses),
            item.LicenseUrl,
            $"https://archive.org/details/{item.Identifier}",
            file?.Name,
            file?.Size,
            file?.LengthSeconds is { } secs ? (int)Math.Round(secs / 60) : null,
            file?.Height);
    }

    public Task<(Stream Stream, string ContentType)?> ThumbnailAsync(string identifier, CancellationToken ct)
    {
        if (!FreeMovieRules.IsValidIdentifier(identifier)) throw new NotFoundException();
        return archive.OpenThumbnailAsync(identifier, ct);
    }

    /// <summary>Queues a film for download into the Movies library (parents).</summary>
    public async Task<MediaDownloadDto> QueueAsync(string identifier, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        state.RequireReady();
        var item = await GetItemAsync(archive, identifier, ct);
        var file = FreeMovieRules.PickPlayableFile(item.Files)
            ?? throw new ValidationException("This item has no video file the app can use.");

        return await downloads.QueueAsync(new MediaDownload
        {
            Kind = MediaDownloadKind.Movie,
            Identifier = item.Identifier,
            Title = item.Title,
            Year = item.Year,
            FileNames = [file.Name],
            SizeBytes = file.Size,
            LicenseUrl = item.LicenseUrl,
            RequestedByUserId = user.Id,
        }, ct);
    }

    /// <summary>Loads an item, failing for missing or withdrawn ones, and fills in a missing year from the title.</summary>
    public static async Task<ArchiveItem> GetItemAsync(IInternetArchive archive, string identifier, CancellationToken ct)
    {
        if (!FreeMovieRules.IsValidIdentifier(identifier)) throw new NotFoundException();
        var item = await archive.GetItemAsync(identifier, ct);
        if (item is null || item.IsDark) throw new NotFoundException("That isn't available on the Internet Archive anymore.");
        return item with { Year = item.Year ?? FreeMovieRules.GuessYear(item.Title, item.Identifier) };
    }

    private static FreeMovieDto ToDto(ArchiveDoc d, Dictionary<string, MediaDownloadStatus> statuses) =>
        new(d.Identifier, d.Title, d.Year ?? FreeMovieRules.GuessYear(d.Title, d.Identifier), FreeMovieRules.PlainText(d.Description, 300), d.Downloads,
            ArchiveThumbUrl(d.Identifier), statuses.TryGetValue(d.Identifier, out var s) ? s : null);

    public static string ArchiveThumbUrl(string identifier) => $"/api/watch/free/{Uri.EscapeDataString(identifier)}/thumb";
}
