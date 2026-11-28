using FamilyOrganizer.Application.Photos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/photos")]
public class PhotosController(PhotoService photos) : ControllerBase
{
    [HttpGet]
    public Task<PhotoPage> List([FromQuery] int skip = 0, [FromQuery] int take = 60, CancellationToken ct = default) =>
        photos.ListAsync(skip, take, ct);

    [HttpGet("screensaver")]
    public Task<IReadOnlyList<ScreensaverPhotoDto>> Screensaver(CancellationToken ct) => photos.ScreensaverAsync(ct);

    /// <summary>Multipart upload; each file succeeds or fails on its own.</summary>
    [HttpPost]
    [RequestSizeLimit(200 * 1024 * 1024)]
    public async Task<IReadOnlyList<PhotoUploadResult>> Upload(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        var files = form.Files.Select(f => new PhotoUpload(f.FileName, f.Length, f.OpenReadStream)).ToList();
        return await photos.UploadAsync(files, ct);
    }

    [HttpPut("{id:guid}")]
    public Task<PhotoDto> Update(Guid id, UpdatePhotoRequest request, CancellationToken ct) => photos.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await photos.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/file")]
    public Task<IActionResult> File(Guid id, CancellationToken ct) => Serve(id, thumbnail: false, ct);

    [HttpGet("{id:guid}/thumb")]
    public Task<IActionResult> Thumb(Guid id, CancellationToken ct) => Serve(id, thumbnail: true, ct);

    // Stored files never change (edits create no new pixels), so they can be cached by the browser for a long time.
    private async Task<IActionResult> Serve(Guid id, bool thumbnail, CancellationToken ct)
    {
        var (path, contentType) = await photos.GetFileAsync(id, thumbnail, ct);
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        var etag = new EntityTagHeaderValue($"\"{id:N}{(thumbnail ? "t" : "f")}\"");
        return PhysicalFile(path, contentType, lastModified: null, entityTag: etag, enableRangeProcessing: false);
    }
}
