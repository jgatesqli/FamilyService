using FamilyOrganizer.Application.Music;
using FamilyOrganizer.Application.Watch;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

/// <summary>
/// The Music app: the family's own music (Jellyfin's Music library), internet radio, and free music from the
/// Internet Archive. Tracks from the library play through /api/watch/items/{id}/play and the media proxy.
/// </summary>
[ApiController]
[Route("api/music")]
public class MusicController(MusicService music, RadioService radio, FreeMusicService free) : ControllerBase
{
    [HttpGet("home")]
    public Task<MusicHomeDto> Home(CancellationToken ct) => music.HomeAsync(ct);

    /// <summary>sort: added (default) | name | year | artist.</summary>
    [HttpGet("albums")]
    public Task<MusicPageDto<MusicAlbumDto>> Albums([FromQuery] string? search, [FromQuery] string? sort,
        [FromQuery] int skip = 0, [FromQuery] int take = 60, CancellationToken ct = default) =>
        music.AlbumsAsync(search, sort, skip, take, ct);

    [HttpGet("albums/{id}")]
    public Task<MusicAlbumDetailDto> Album(string id, CancellationToken ct) => music.AlbumAsync(id, ct);

    [HttpGet("artists")]
    public Task<MusicPageDto<MusicArtistDto>> Artists([FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 60,
        CancellationToken ct = default) => music.ArtistsAsync(search, skip, take, ct);

    [HttpGet("artists/{id}")]
    public Task<MusicArtistDetailDto> Artist(string id, CancellationToken ct) => music.ArtistAsync(id, ct);

    [HttpGet("songs")]
    public Task<MusicPageDto<MusicTrackDto>> Songs([FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 100,
        CancellationToken ct = default) => music.SongsAsync(search, skip, take, ct);

    [HttpGet("shuffle")]
    public Task<IReadOnlyList<MusicTrackDto>> Shuffle([FromQuery] string? albumId, [FromQuery] string? artistId, CancellationToken ct) =>
        music.ShuffleAsync(albumId, artistId, ct);

    // ---- Radio -------------------------------------------------------------

    [HttpGet("radio/allowed")]
    public async Task<object> RadioAllowed(CancellationToken ct) => new { allowed = await radio.IsRadioAllowedAsync(ct) };

    [HttpGet("radio/search")]
    public Task<IReadOnlyList<RadioStationDto>> SearchRadio([FromQuery] string? name, [FromQuery] string? tag, [FromQuery] string? country,
        [FromQuery] int page = 1, CancellationToken ct = default) => radio.SearchAsync(name, tag, country, page, ct);

    [HttpGet("radio/tags")]
    public Task<IReadOnlyList<RadioTagDto>> RadioTags(CancellationToken ct) => radio.TagsAsync(ct);

    [HttpGet("radio/favorites")]
    public Task<IReadOnlyList<RadioStationDto>> Favorites(CancellationToken ct) => radio.FavoritesAsync(ct);

    [HttpPut("radio/favorites/{uuid}")]
    public Task<RadioStationDto> AddFavorite(string uuid, CancellationToken ct) => radio.AddFavoriteAsync(uuid, ct);

    [HttpDelete("radio/favorites/{uuid}")]
    public async Task<IActionResult> RemoveFavorite(string uuid, CancellationToken ct)
    {
        await radio.RemoveFavoriteAsync(uuid, ct);
        return NoContent();
    }

    /// <summary>The station's audio, relayed by the server for as long as the player listens.</summary>
    [HttpGet("radio/{uuid}/stream")]
    public async Task<IActionResult> RadioStream(string uuid, CancellationToken ct)
    {
        var stream = await radio.OpenStreamAsync(uuid, ct);
        Response.Headers.CacheControl = "no-store";
        HttpContext.Response.RegisterForDisposeAsync(stream);
        return File(stream.Stream, stream.ContentType);
    }

    [HttpGet("radio/{uuid}/icon")]
    public async Task<IActionResult> RadioIcon(string uuid, CancellationToken ct)
    {
        if (await radio.IconAsync(uuid, ct) is not { } icon) return NotFound();
        Response.Headers.CacheControl = "private, max-age=604800";
        return File(icon.Bytes, icon.ContentType);
    }

    // ---- Free music (Internet Archive) -------------------------------------

    /// <summary>collection: live (concerts) | netlabels.</summary>
    [HttpGet("archive")]
    public Task<FreeAlbumPageDto> SearchArchive([FromQuery] string collection = "live", [FromQuery] string? search = null,
        [FromQuery] int page = 1, CancellationToken ct = default) => free.SearchAsync(collection, search, page, ct);

    [HttpGet("archive/{identifier}")]
    public Task<FreeAlbumDetailDto> ArchiveItem(string identifier, CancellationToken ct) => free.GetAsync(identifier, ct);

    [HttpPost("archive/{identifier}/download")]
    public Task<MediaDownloadDto> DownloadAlbum(string identifier, CancellationToken ct) => free.QueueAsync(identifier, ct);

    /// <summary>One track streamed from the Archive; Range requests pass through so the player can seek.</summary>
    [HttpGet("archive/{identifier}/tracks/{fileName}")]
    public async Task<IActionResult> ArchiveTrack(string identifier, string fileName, CancellationToken ct)
    {
        var file = await free.OpenTrackAsync(identifier, fileName, Request.Headers.Range.ToString() is { Length: > 0 } r ? r : null, ct);
        HttpContext.Response.RegisterForDisposeAsync(file);
        Response.StatusCode = file.StatusCode;
        Response.Headers.AcceptRanges = "bytes";
        Response.Headers.CacheControl = "private, max-age=86400";
        if (file.ContentRange is { } range) Response.Headers.ContentRange = range;
        if (file.Length is { } length) Response.ContentLength = length;
        Response.ContentType = file.ContentType;
        await file.Stream.CopyToAsync(Response.Body, ct);
        return new EmptyResult();
    }
}
