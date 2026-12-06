using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Watch;

namespace FamilyOrganizer.Application.Music;

public record MusicAlbumDto(string Id, string Name, string? Artist, string? ArtistId, int? Year, string? ImageUrl);

public record MusicArtistDto(string Id, string Name, string? ImageUrl);

public record MusicTrackDto(
    string Id,
    string Name,
    string? Artist,
    string? Album,
    string? AlbumId,
    int? DurationSeconds,
    int? Track,
    int? Disc,
    string? ImageUrl);

public record MusicPageDto<T>(IReadOnlyList<T> Items, int Total);

public record MusicAlbumDetailDto(MusicAlbumDto Album, IReadOnlyList<MusicTrackDto> Tracks);

public record MusicArtistDetailDto(MusicArtistDto Artist, IReadOnlyList<MusicAlbumDto> Albums);

public record MusicHomeDto(IReadOnlyList<MusicAlbumDto> RecentAlbums, IReadOnlyList<MusicTrackDto> RecentlyPlayed, int AlbumCount);

/// <summary>
/// The family's own music, from Jellyfin's Music library. Calls run as the listener's own Jellyfin user (so
/// "recently played" is personal); tracks play through the same endpoint and media proxy as video.
/// </summary>
[Service]
public class MusicService(WatchProfileService profiles)
{
    private const long TicksPerSecond = 10_000_000;

    public async Task<MusicHomeDto> HomeAsync(CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        var albums = profiles.CallAsync(s, HttpMethod.Get,
            $"/Items?userId={s.UserId}&includeItemTypes=MusicAlbum&recursive=true&sortBy=DateCreated,SortName&sortOrder=Descending&limit=18&enableTotalRecordCount=true", null, ct);
        var played = profiles.CallAsync(s, HttpMethod.Get,
            $"/Items?userId={s.UserId}&includeItemTypes=Audio&recursive=true&filters=IsPlayed&sortBy=DatePlayed&sortOrder=Descending&limit=20", null, ct);
        await Task.WhenAll(albums, played);
        return new MusicHomeDto(
            albums.Result?["Items"].Objects().Select(MapAlbum).ToList() ?? [],
            played.Result?["Items"].Objects().Select(MapTrack).ToList() ?? [],
            albums.Result?["TotalRecordCount"].Int() ?? 0);
    }

    /// <summary>sort: added (default) | name | year | artist.</summary>
    public async Task<MusicPageDto<MusicAlbumDto>> AlbumsAsync(string? search, string? sort, int skip, int take, CancellationToken ct)
    {
        var (sortBy, order) = sort switch
        {
            "name" => ("SortName", "Ascending"),
            "year" => ("ProductionYear,SortName", "Descending"),
            "artist" => ("AlbumArtist,SortName", "Ascending"),
            _ => ("DateCreated,SortName", "Descending"),
        };
        var s = await profiles.GetCurrentAsync(ct);
        var result = await profiles.CallAsync(s, HttpMethod.Get,
            $"/Items?userId={s.UserId}&includeItemTypes=MusicAlbum&recursive=true&sortBy={sortBy}&sortOrder={order}" + Page(skip, take) + Search(search), null, ct);
        return new MusicPageDto<MusicAlbumDto>(result?["Items"].Objects().Select(MapAlbum).ToList() ?? [], result?["TotalRecordCount"].Int() ?? 0);
    }

    public async Task<MusicPageDto<MusicArtistDto>> ArtistsAsync(string? search, int skip, int take, CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        var result = await profiles.CallAsync(s, HttpMethod.Get,
            $"/Artists/AlbumArtists?userId={s.UserId}&sortBy=SortName&sortOrder=Ascending" + Page(skip, take) + Search(search), null, ct);
        return new MusicPageDto<MusicArtistDto>(result?["Items"].Objects().Select(MapArtist).ToList() ?? [], result?["TotalRecordCount"].Int() ?? 0);
    }

    public async Task<MusicPageDto<MusicTrackDto>> SongsAsync(string? search, int skip, int take, CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        var result = await profiles.CallAsync(s, HttpMethod.Get,
            $"/Items?userId={s.UserId}&includeItemTypes=Audio&recursive=true&sortBy=SortName&sortOrder=Ascending" + Page(skip, take) + Search(search), null, ct);
        return new MusicPageDto<MusicTrackDto>(result?["Items"].Objects().Select(MapTrack).ToList() ?? [], result?["TotalRecordCount"].Int() ?? 0);
    }

    public async Task<MusicAlbumDetailDto> AlbumAsync(string id, CancellationToken ct)
    {
        RequireId(id);
        var s = await profiles.GetCurrentAsync(ct);
        var album = await profiles.CallAsync(s, HttpMethod.Get, $"/Items/{id}?userId={s.UserId}", null, ct) as JsonObject ?? throw new NotFoundException();
        var tracks = await profiles.CallAsync(s, HttpMethod.Get,
            $"/Items?userId={s.UserId}&parentId={id}&includeItemTypes=Audio&recursive=true&sortBy=ParentIndexNumber,IndexNumber,SortName&sortOrder=Ascending", null, ct);
        return new MusicAlbumDetailDto(MapAlbum(album), tracks?["Items"].Objects().Select(MapTrack).ToList() ?? []);
    }

    public async Task<MusicArtistDetailDto> ArtistAsync(string id, CancellationToken ct)
    {
        RequireId(id);
        var s = await profiles.GetCurrentAsync(ct);
        var artist = await profiles.CallAsync(s, HttpMethod.Get, $"/Items/{id}?userId={s.UserId}", null, ct) as JsonObject ?? throw new NotFoundException();
        var albums = await profiles.CallAsync(s, HttpMethod.Get,
            $"/Items?userId={s.UserId}&albumArtistIds={id}&includeItemTypes=MusicAlbum&recursive=true&sortBy=ProductionYear,SortName&sortOrder=Descending", null, ct);
        return new MusicArtistDetailDto(MapArtist(artist), albums?["Items"].Objects().Select(MapAlbum).ToList() ?? []);
    }

    /// <summary>Up to 200 random tracks: from the whole library, one album, or one artist.</summary>
    public async Task<IReadOnlyList<MusicTrackDto>> ShuffleAsync(string? albumId, string? artistId, CancellationToken ct)
    {
        if (albumId is not null) RequireId(albumId);
        if (artistId is not null) RequireId(artistId);
        var s = await profiles.GetCurrentAsync(ct);
        var query = $"/Items?userId={s.UserId}&includeItemTypes=Audio&recursive=true&sortBy=Random&limit=200"
            + (albumId is null ? "" : $"&parentId={albumId}")
            + (artistId is null ? "" : $"&artistIds={artistId}");
        var result = await profiles.CallAsync(s, HttpMethod.Get, query, null, ct);
        return result?["Items"].Objects().Select(MapTrack).ToList() ?? [];
    }

    public static MusicAlbumDto MapAlbum(JsonObject a)
    {
        var id = a["Id"].Str() ?? "";
        var artist = a["AlbumArtists"].Objects().FirstOrDefault();
        var tag = a["ImageTags"]?["Primary"].Str();
        return new MusicAlbumDto(id, a["Name"].Str() ?? "", artist?["Name"].Str() ?? a["AlbumArtist"].Str(), artist?["Id"].Str(),
            a["ProductionYear"].Int(), tag is null ? null : WatchUrls.Image(id, "Primary", tag, 400));
    }

    public static MusicArtistDto MapArtist(JsonObject a)
    {
        var id = a["Id"].Str() ?? "";
        var tag = a["ImageTags"]?["Primary"].Str();
        return new MusicArtistDto(id, a["Name"].Str() ?? "", tag is null ? null : WatchUrls.Image(id, "Primary", tag, 400));
    }

    public static MusicTrackDto MapTrack(JsonObject t) =>
        new(t["Id"].Str() ?? "",
            t["Name"].Str() ?? "",
            ArtistOf(t),
            t["Album"].Str(),
            t["AlbumId"].Str(),
            t["RunTimeTicks"].Long() is { } ticks ? (int)(ticks / TicksPerSecond) : null,
            t["IndexNumber"].Int(),
            t["ParentIndexNumber"].Int(),
            TrackImageUrl(t, 300));

    /// <summary>The track's artist(s), falling back to the album artist.</summary>
    public static string? ArtistOf(JsonObject t) =>
        t["Artists"] is JsonArray artists && artists.Select(a => a.Str()).OfType<string>().ToList() is { Count: > 0 } names
            ? string.Join(", ", names)
            : t["AlbumArtist"].Str();

    /// <summary>The track's own artwork, else its album's.</summary>
    public static string? TrackImageUrl(JsonObject t, int maxWidth)
    {
        if (t["ImageTags"]?["Primary"].Str() is { } tag) return WatchUrls.Image(t["Id"].Str() ?? "", "Primary", tag, maxWidth);
        if (t["AlbumId"].Str() is { } albumId && t["AlbumPrimaryImageTag"].Str() is { } albumTag) return WatchUrls.Image(albumId, "Primary", albumTag, maxWidth);
        return null;
    }

    private static string Page(int skip, int take) => $"&startIndex={Math.Max(0, skip)}&limit={Math.Clamp(take, 1, 200)}&enableTotalRecordCount=true";

    private static string Search(string? search) => string.IsNullOrWhiteSpace(search) ? "" : $"&searchTerm={Uri.EscapeDataString(search.Trim())}";

    private static void RequireId(string id)
    {
        if (!Guid.TryParse(id, out _)) throw new NotFoundException();
    }
}
