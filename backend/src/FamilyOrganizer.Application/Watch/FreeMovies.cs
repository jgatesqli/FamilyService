using System.Text.RegularExpressions;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Watch;

public record ArchiveSearchResult(int Total, IReadOnlyList<ArchiveDoc> Docs);

public record ArchiveDoc(string Identifier, string Title, int? Year, string? Description, long Downloads);

public record ArchiveFile(string Name, string Format, long? Size, double? LengthSeconds, int? Height);

public record ArchiveItem(string Identifier, string Title, int? Year, string? Description, string? LicenseUrl, bool IsDark, IReadOnlyList<ArchiveFile> Files);

/// <summary>The Internet Archive (archive.org): search, item details and file downloads.</summary>
public interface IInternetArchive
{
    Task<ArchiveSearchResult> SearchAsync(string? search, int page, int rows, CancellationToken ct);
    Task<ArchiveItem?> GetItemAsync(string identifier, CancellationToken ct);

    /// <summary>The item's thumbnail image, or null if it has none.</summary>
    Task<(Stream Stream, string ContentType)?> OpenThumbnailAsync(string identifier, CancellationToken ct);

    /// <summary>Starts downloading a file; returns its stream and length (when known).</summary>
    Task<(Stream Stream, long? Length)> OpenFileAsync(string identifier, string fileName, CancellationToken ct);
}

public record FreeMovieDto(
    string Identifier,
    string Title,
    int? Year,
    string? Description,
    long Downloads,
    string ThumbUrl,
    MovieDownloadStatus? Status);

public record FreeMoviePageDto(IReadOnlyList<FreeMovieDto> Items, int Total, int Page);

public record FreeMovieDetailDto(
    FreeMovieDto Movie,
    string? LicenseUrl,
    string PageUrl,
    string? FileName,
    long? SizeBytes,
    int? RuntimeMinutes,
    int? Height);

public record MovieDownloadDto(
    Guid Id,
    string Identifier,
    string Title,
    int? Year,
    MovieDownloadStatus Status,
    long DownloadedBytes,
    long? SizeBytes,
    string? Error,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc);

/// <summary>Rules for public-domain movie downloads (pure, unit-tested).</summary>
public static partial class FreeMovieRules
{
    /// <summary>The Internet Archive collection of public-domain and freely licensed feature films.</summary>
    public const string Collection = "feature_films";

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
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).ToHashSet();
        var clean = new string(title.Select(c => invalid.Contains(c) || char.IsControl(c) ? ' ' : c).ToArray());
        clean = Regex.Replace(clean, @"\s+", " ").Trim().TrimEnd('.');
        if (clean.Length > 120) clean = clean[..120].Trim();
        if (clean.Length == 0) clean = "Untitled";
        return year is null ? clean : $"{clean} ({year})";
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
public class MovieDownloadSignal
{
    private readonly SemaphoreSlim _signal = new(0);

    public void Wake() => _signal.Release();

    public Task WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);
}

/// <summary>
/// Browse public-domain films on the Internet Archive and copy them into the Movies library. Anyone can browse;
/// parents choose what gets downloaded.
/// </summary>
[Service]
public class FreeMovieService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IInternetArchive archive,
    IAuditLog audit,
    IChangeNotifier notifier,
    MovieDownloadSignal signal,
    WatchState state)
{
    private const int PageSize = 24;

    public async Task<FreeMoviePageDto> SearchAsync(string? search, int page, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 400);
        var result = await archive.SearchAsync(search, page, PageSize, ct);
        var statuses = await StatusesAsync(result.Docs.Select(d => d.Identifier).ToList(), ct);
        return new FreeMoviePageDto(result.Docs.Select(d => ToDto(d, statuses)).ToList(), result.Total, page);
    }

    public async Task<FreeMovieDetailDto> GetAsync(string identifier, CancellationToken ct)
    {
        var item = await GetItemAsync(identifier, ct);
        var file = FreeMovieRules.PickPlayableFile(item.Files);
        var statuses = await StatusesAsync([identifier], ct);
        var doc = new ArchiveDoc(item.Identifier, item.Title, item.Year, FreeMovieRules.PlainText(item.Description, 2000), 0);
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
    public async Task<MovieDownloadDto> QueueAsync(string identifier, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        state.RequireReady();
        var active = await db.Set<MovieDownload>().AnyAsync(d => d.Identifier == identifier
            && (d.Status == MovieDownloadStatus.Queued || d.Status == MovieDownloadStatus.Downloading || d.Status == MovieDownloadStatus.Done), ct);
        if (active) throw new ConflictException("That movie is already in the library or on its way.");

        var item = await GetItemAsync(identifier, ct);
        var file = FreeMovieRules.PickPlayableFile(item.Files)
            ?? throw new ValidationException("This item has no video file the app can use.");

        var download = new MovieDownload
        {
            Identifier = item.Identifier,
            Title = item.Title.Length > 300 ? item.Title[..300] : item.Title,
            Year = item.Year,
            FileName = file.Name,
            SizeBytes = file.Size,
            LicenseUrl = item.LicenseUrl,
            RequestedByUserId = user.Id,
            Status = MovieDownloadStatus.Queued,
        };
        db.Set<MovieDownload>().Add(download);
        await audit.RecordAsync("watch.download-queued", "MovieDownload", download.Id, $"Added \"{download.Title}\" to the movie library", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Watch);
        signal.Wake();
        return ToDto(download);
    }

    public async Task<IReadOnlyList<MovieDownloadDto>> ListDownloadsAsync(CancellationToken ct)
    {
        var list = await db.Set<MovieDownload>().AsNoTracking().OrderByDescending(d => d.CreatedAtUtc).Take(50).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    /// <summary>Stops a queued or running download, or forgets a finished/failed one (the file stays in the library).</summary>
    public async Task CancelAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var download = await db.Set<MovieDownload>().FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException();
        if (download.Status is MovieDownloadStatus.Queued or MovieDownloadStatus.Downloading)
        {
            download.Status = MovieDownloadStatus.Cancelled;
            await audit.RecordAsync("watch.download-cancelled", "MovieDownload", download.Id, $"Cancelled download of \"{download.Title}\"", ct);
        }
        else
        {
            db.Set<MovieDownload>().Remove(download);
        }
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Watch);
    }

    private async Task<ArchiveItem> GetItemAsync(string identifier, CancellationToken ct)
    {
        if (!FreeMovieRules.IsValidIdentifier(identifier)) throw new NotFoundException();
        var item = await archive.GetItemAsync(identifier, ct);
        if (item is null || item.IsDark) throw new NotFoundException("That movie isn't available on the Internet Archive anymore.");
        return item with { Year = item.Year ?? FreeMovieRules.GuessYear(item.Title, item.Identifier) };
    }

    private async Task<Dictionary<string, MovieDownloadStatus>> StatusesAsync(List<string> ids, CancellationToken ct)
    {
        var rows = await db.Set<MovieDownload>().AsNoTracking()
            .Where(d => ids.Contains(d.Identifier) && d.Status != MovieDownloadStatus.Cancelled)
            .OrderBy(d => d.CreatedAtUtc)
            .Select(d => new { d.Identifier, d.Status })
            .ToListAsync(ct);
        var map = new Dictionary<string, MovieDownloadStatus>();
        foreach (var r in rows) map[r.Identifier] = r.Status;
        return map;
    }

    private static FreeMovieDto ToDto(ArchiveDoc d, Dictionary<string, MovieDownloadStatus> statuses) =>
        new(d.Identifier, d.Title, d.Year ?? FreeMovieRules.GuessYear(d.Title, d.Identifier), FreeMovieRules.PlainText(d.Description, 300), d.Downloads,
            $"/api/watch/free/{Uri.EscapeDataString(d.Identifier)}/thumb", statuses.TryGetValue(d.Identifier, out var s) ? s : null);

    public static MovieDownloadDto ToDto(MovieDownload d) =>
        new(d.Id, d.Identifier, d.Title, d.Year, d.Status, d.DownloadedBytes, d.SizeBytes, d.Error, d.CreatedAtUtc, d.CompletedAtUtc);
}
