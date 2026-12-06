using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Domain.Watch;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

/// <summary>
/// The TV app (code name "watch"): live TV, movies and shows from the household's Jellyfin server, plus the media
/// server's status, profiles and download queue, which the Music app shares.
/// </summary>
[ApiController]
[Route("api/watch")]
public class WatchController(WatchService watch, WatchAdminService admin, FreeMovieService free, MediaDownloadService downloads) : ControllerBase
{
    [HttpGet("status")]
    public Task<WatchStatusDto> Status(CancellationToken ct) => admin.StatusAsync(ct);

    [HttpGet("home")]
    public Task<WatchHomeDto> Home(CancellationToken ct) => watch.HomeAsync(ct);

    /// <summary>kind: movies | shows. sort: added (default) | name | rating.</summary>
    [HttpGet("library/{kind}")]
    public Task<WatchPageDto> Library(string kind, [FromQuery] string? search, [FromQuery] string? sort,
        [FromQuery] int skip = 0, [FromQuery] int take = 48, CancellationToken ct = default) =>
        watch.LibraryAsync(kind, search, sort, skip, take, ct);

    [HttpGet("items/{id}")]
    public Task<WatchItemDetailDto> Item(string id, CancellationToken ct) => watch.ItemAsync(id, ct);

    [HttpGet("shows/{id}/episodes")]
    public Task<IReadOnlyList<WatchItemDto>> Episodes(string id, [FromQuery] string? seasonId, CancellationToken ct) =>
        watch.EpisodesAsync(id, seasonId, ct);

    [HttpGet("live")]
    public Task<IReadOnlyList<WatchChannelDto>> Live(CancellationToken ct) => watch.LiveChannelsAsync(ct);

    [HttpPost("items/{id}/play")]
    public Task<WatchPlayDto> Play(string id, PlayRequest request, CancellationToken ct) => watch.PlayAsync(id, request, ct);

    [HttpPost("playing/progress")]
    public async Task<IActionResult> Progress(PlaybackReport report, CancellationToken ct)
    {
        await watch.ReportProgressAsync(report, ct);
        return NoContent();
    }

    /// <summary>Also sent (as a keepalive request) when the page closes mid-video.</summary>
    [HttpPost("playing/stopped")]
    public async Task<IActionResult> Stopped(PlaybackReport report, CancellationToken ct)
    {
        await watch.ReportStoppedAsync(report, ct);
        return NoContent();
    }

    // ---- Settings ----------------------------------------------------------

    [HttpGet("ratings")]
    public IReadOnlyList<RatingOptionDto> Ratings() => WatchAdminService.Ratings();

    [HttpGet("profiles")]
    public Task<IReadOnlyList<WatchProfileDto>> Profiles(CancellationToken ct) => admin.ProfilesAsync(ct);

    [HttpPut("profiles/family")]
    public Task<WatchProfileDto> UpdateFamilyProfile(UpdateWatchProfileRequest request, CancellationToken ct) =>
        admin.UpdateProfileAsync(null, request, ct);

    [HttpPut("profiles/{userId:guid}")]
    public Task<WatchProfileDto> UpdateProfile(Guid userId, UpdateWatchProfileRequest request, CancellationToken ct) =>
        admin.UpdateProfileAsync(userId, request, ct);

    [HttpPut("playlists")]
    public Task<WatchStatusDto> UpdatePlaylists(UpdatePlaylistsRequest request, CancellationToken ct) => admin.UpdatePlaylistsAsync(request, ct);

    [HttpPost("guide/refresh")]
    public async Task<IActionResult> RefreshGuide(CancellationToken ct)
    {
        await admin.RefreshGuideAsync(ct);
        return NoContent();
    }

    [HttpPost("library/rescan")]
    public async Task<IActionResult> Rescan(CancellationToken ct)
    {
        await admin.RescanAsync(ct);
        return NoContent();
    }

    [HttpPost("vpn/check")]
    public Task<VpnCheckDto> CheckVpn(CancellationToken ct) => admin.CheckVpnAsync(ct);

    // ---- Free movies (Internet Archive) ------------------------------------

    [HttpGet("free")]
    public Task<FreeMoviePageDto> FreeMovies([FromQuery] string? search, [FromQuery] int page = 1, CancellationToken ct = default) =>
        free.SearchAsync(search, page, ct);

    [HttpGet("free/{identifier}")]
    public Task<FreeMovieDetailDto> FreeMovie(string identifier, CancellationToken ct) => free.GetAsync(identifier, ct);

    [HttpGet("free/{identifier}/thumb")]
    public async Task<IActionResult> FreeMovieThumb(string identifier, CancellationToken ct)
    {
        var thumb = await free.ThumbnailAsync(identifier, ct);
        if (thumb is not { } t) return NotFound();
        Response.Headers.CacheControl = "private, max-age=604800";
        return File(t.Stream, t.ContentType);
    }

    [HttpPost("free/{identifier}/download")]
    public Task<MediaDownloadDto> Download(string identifier, CancellationToken ct) => free.QueueAsync(identifier, ct);

    /// <summary>The shared download queue (movies and music); kind narrows it to one library.</summary>
    [HttpGet("downloads")]
    public Task<IReadOnlyList<MediaDownloadDto>> Downloads([FromQuery] MediaDownloadKind? kind, CancellationToken ct) => downloads.ListAsync(kind, ct);

    [HttpDelete("downloads/{id:guid}")]
    public async Task<IActionResult> CancelDownload(Guid id, CancellationToken ct)
    {
        await downloads.CancelAsync(id, ct);
        return NoContent();
    }
}
