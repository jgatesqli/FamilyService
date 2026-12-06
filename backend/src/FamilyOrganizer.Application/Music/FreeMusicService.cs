using System.Text.RegularExpressions;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Domain.Watch;

namespace FamilyOrganizer.Application.Music;

public record FreeAlbumDto(
    string Identifier,
    string Title,
    string? Artist,
    int? Year,
    long Downloads,
    string ThumbUrl,
    MediaDownloadStatus? Status);

public record FreeAlbumPageDto(IReadOnlyList<FreeAlbumDto> Items, int Total, int Page);

/// <summary>A track that plays straight from the Archive through the app (StreamUrl), before or without downloading.</summary>
public record FreeTrackDto(string FileName, string Title, string? Artist, int? Track, int? DurationSeconds, long? SizeBytes, string StreamUrl);

public record FreeAlbumDetailDto(
    FreeAlbumDto Album,
    string? Description,
    string? LicenseUrl,
    string PageUrl,
    bool StreamOnly,
    long? SizeBytes,
    IReadOnlyList<FreeTrackDto> Tracks);

/// <summary>Rules for Internet Archive music (pure, unit-tested).</summary>
public static partial class FreeMusicRules
{
    /// <summary>Collections to browse: the Live Music Archive (concerts by taper-friendly bands) and Creative Commons netlabels.</summary>
    public static string QueryFor(string collection) => collection switch
    {
        "live" => "collection:etree AND mediatype:etree",
        "netlabels" => "collection:netlabels AND mediatype:audio AND NOT " + FreeMovieRules.FamilyFilter,
        _ => throw new ValidationException("Unknown collection."),
    };

    private static readonly string[] Formats = ["VBR MP3", "MP3", "128Kbps MP3", "64Kbps MP3", "Ogg Vorbis"];

    [GeneratedRegex(@"^[^/\\]+\.(mp3|ogg)$", RegexOptions.IgnoreCase)]
    private static partial Regex TrackFileName();

    /// <summary>A file name the player may stream: a top-level MP3/Ogg, no paths.</summary>
    public static bool IsTrackFile(string? name) => name is not null && !name.Contains("..") && TrackFileName().IsMatch(name);

    /// <summary>
    /// The album's tracks in one format (MP3 when there is one, since every browser plays it, else Ogg), in track order.
    /// Items often carry the same tracks in several formats; mixing them would duplicate the album.
    /// </summary>
    public static IReadOnlyList<ArchiveFile> PickTracks(IEnumerable<ArchiveFile> files)
    {
        var list = files.Where(f => IsTrackFile(f.Name)).ToList();
        foreach (var format in Formats)
        {
            var tracks = list.Where(f => f.Format == format).ToList();
            if (tracks.Count == 0) continue;
            return tracks.OrderBy(f => TrackNumber(f.Track) ?? int.MaxValue).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
        return [];
    }

    /// <summary>"3", "3/15" -> 3.</summary>
    public static int? TrackNumber(string? track) =>
        track is not null && int.TryParse(track.Split('/')[0].Trim(), out var n) ? n : null;
}

/// <summary>
/// Free music from the Internet Archive: listen straight away (streamed through the server), and parents can add an
/// album or concert to the Music library. Bands that allow streaming but not downloads ("stream_only") can only be
/// played.
/// </summary>
[Service]
public class FreeMusicService(ICurrentUser currentUser, IInternetArchive archive, MediaDownloadService downloads, WatchState state)
{
    private const int PageSize = 24;

    public async Task<FreeAlbumPageDto> SearchAsync(string collection, string? search, int page, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 400);
        var result = await archive.SearchAsync(FreeMusicRules.QueryFor(collection), search, page, PageSize, ct);
        var statuses = await downloads.StatusesAsync(result.Docs.Select(d => d.Identifier).ToList(), ct);
        return new FreeAlbumPageDto(result.Docs.Select(d => ToDto(d.Identifier, d.Title, d.Creator, d.Year, d.Downloads, statuses)).ToList(), result.Total, page);
    }

    public async Task<FreeAlbumDetailDto> GetAsync(string identifier, CancellationToken ct)
    {
        var item = await FreeMovieService.GetItemAsync(archive, identifier, ct);
        var tracks = FreeMusicRules.PickTracks(item.Files);
        var statuses = await downloads.StatusesAsync([identifier], ct);
        return new FreeAlbumDetailDto(
            ToDto(item.Identifier, item.Title, item.Creator, item.Year, 0, statuses),
            FreeMovieRules.PlainText(item.Description, 2000),
            item.LicenseUrl,
            $"https://archive.org/details/{item.Identifier}",
            item.StreamOnly,
            tracks.Sum(t => t.Size ?? 0) is > 0 and var size ? size : null,
            tracks.Select(t => new FreeTrackDto(
                t.Name,
                string.IsNullOrWhiteSpace(t.Title) ? Path.GetFileNameWithoutExtension(t.Name) : t.Title,
                t.Creator ?? item.Creator,
                FreeMusicRules.TrackNumber(t.Track),
                t.LengthSeconds is { } secs ? (int)Math.Round(secs) : null,
                t.Size,
                StreamUrl(item.Identifier, t.Name))).ToList());
    }

    /// <summary>Queues an album or concert for download into the Music library (parents).</summary>
    public async Task<MediaDownloadDto> QueueAsync(string identifier, CancellationToken ct)
    {
        var user = await currentUser.RequireParentAsync(ct);
        state.RequireReady();
        var item = await FreeMovieService.GetItemAsync(archive, identifier, ct);
        if (item.StreamOnly) throw new ValidationException("The artist allows listening to this, but not downloading it.");
        var tracks = FreeMusicRules.PickTracks(item.Files);
        if (tracks.Count == 0) throw new ValidationException("This item has no music files the app can use.");

        return await downloads.QueueAsync(new MediaDownload
        {
            Kind = MediaDownloadKind.Music,
            Identifier = item.Identifier,
            Title = item.Title,
            Artist = item.Creator ?? tracks.Select(t => t.Creator).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)),
            Year = item.Year,
            FileNames = tracks.Select(t => t.Name).ToList(),
            SizeBytes = tracks.Sum(t => t.Size ?? 0) is > 0 and var size ? size : null,
            LicenseUrl = item.LicenseUrl,
            RequestedByUserId = user.Id,
        }, ct);
    }

    /// <summary>Streams one track from the Archive (Range requests pass through, so seeking works).</summary>
    public async Task<ArchiveFileStream> OpenTrackAsync(string identifier, string fileName, string? range, CancellationToken ct)
    {
        if (!FreeMovieRules.IsValidIdentifier(identifier) || !FreeMusicRules.IsTrackFile(fileName)) throw new NotFoundException();
        return await archive.OpenFileAsync(identifier, fileName, range, ct);
    }

    public static string StreamUrl(string identifier, string fileName) =>
        $"/api/music/archive/{Uri.EscapeDataString(identifier)}/tracks/{Uri.EscapeDataString(fileName)}";

    private static FreeAlbumDto ToDto(string id, string title, string? creator, int? year, long downloads, Dictionary<string, MediaDownloadStatus> statuses) =>
        new(id, title, creator, year ?? FreeMovieRules.GuessYear(title, id), downloads, FreeMovieService.ArchiveThumbUrl(id),
            statuses.TryGetValue(id, out var s) ? s : null);
}
