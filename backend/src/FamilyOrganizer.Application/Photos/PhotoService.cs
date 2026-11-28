using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Photos;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Application.Photos;

[Service]
public class PhotoService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IPhotoStore store,
    IAuditLog audit,
    IChangeNotifier notifier,
    ILogger<PhotoService> logger)
{
    public async Task<PhotoPage> ListAsync(int skip, int take, CancellationToken ct)
    {
        take = Math.Clamp(take, 1, 200);
        var total = await db.Set<Photo>().CountAsync(ct);
        var items = await (
                from p in db.Set<Photo>().AsNoTracking()
                join u in db.Set<User>() on p.UploadedByUserId equals u.Id into uploader
                from u in uploader.DefaultIfEmpty()
                orderby p.UploadedAtUtc descending
                select new PhotoDto(p.Id, p.Caption, p.Width, p.Height, p.TakenAt, p.IncludeInScreensaver,
                    p.UploadedByUserId, u != null ? u.Name : null, p.UploadedAtUtc, p.OriginalFileName, p.SizeBytes))
            .Skip(Math.Max(0, skip))
            .Take(take)
            .ToListAsync(ct);
        return new PhotoPage(items, total);
    }

    /// <summary>Photos for the slideshow, in random order.</summary>
    public async Task<IReadOnlyList<ScreensaverPhotoDto>> ScreensaverAsync(CancellationToken ct)
    {
        var photos = await db.Set<Photo>().AsNoTracking()
            .Where(p => p.IncludeInScreensaver)
            .Select(p => new ScreensaverPhotoDto(p.Id, p.Width, p.Height, p.Caption))
            .ToListAsync(ct);
        return photos.OrderBy(_ => Random.Shared.Next()).ToList();
    }

    public async Task<IReadOnlyList<PhotoUploadResult>> UploadAsync(IReadOnlyList<PhotoUpload> files, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        if (files.Count == 0) throw new ValidationException("Choose at least one photo to upload.");

        var results = new List<PhotoUploadResult>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.FileName ?? "photo");
            if (!PhotoRules.IsAllowedExtension(name))
            {
                results.Add(new PhotoUploadResult(name, null, "Only JPEG, PNG, WebP and HEIC photos are supported."));
                continue;
            }
            if (file.Length > PhotoRules.MaxFileBytes)
            {
                results.Add(new PhotoUploadResult(name, null, "File is larger than 25 MB."));
                continue;
            }
            if (file.Length == 0)
            {
                results.Add(new PhotoUploadResult(name, null, "File is empty."));
                continue;
            }

            try
            {
                await using var stream = file.OpenReadStream();
                var stored = await store.SaveAsync(stream, name, ct);
                var photo = new Photo
                {
                    FileName = stored.FileName,
                    ThumbnailFileName = stored.ThumbnailFileName,
                    OriginalFileName = name.Length > 255 ? name[..255] : name,
                    ContentType = stored.ContentType,
                    SizeBytes = stored.SizeBytes,
                    Width = stored.Width,
                    Height = stored.Height,
                    TakenAt = stored.TakenAt,
                    UploadedByUserId = user.Id,
                };
                db.Set<Photo>().Add(photo);
                await audit.RecordAsync("photo.uploaded", "Photo", photo.Id, $"Uploaded photo \"{photo.OriginalFileName}\"", ct);
                await db.SaveChangesAsync(ct);
                results.Add(new PhotoUploadResult(name, ToDto(photo, user.Name), null));
            }
            catch (ValidationException ex)
            {
                results.Add(new PhotoUploadResult(name, null, ex.Message));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Failed to process photo {FileName}", name);
                results.Add(new PhotoUploadResult(name, null, "This photo couldn't be processed."));
            }
        }

        if (results.Any(r => r.Photo is not null)) await notifier.NotifyAsync(ChangeTopics.Photos);
        return results;
    }

    public async Task<PhotoDto> UpdateAsync(Guid id, UpdatePhotoRequest request, CancellationToken ct)
    {
        var photo = await RequireEditableAsync(id, ct);
        photo.Caption = PhotoRules.NormalizeCaption(request.Caption);
        photo.IncludeInScreensaver = request.IncludeInScreensaver;
        await audit.RecordAsync("photo.updated", "Photo", photo.Id, $"Updated photo \"{photo.OriginalFileName}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Photos);
        return ToDto(photo, await UploaderNameAsync(photo, ct));
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var photo = await RequireEditableAsync(id, ct);
        db.Set<Photo>().Remove(photo);
        await audit.RecordAsync("photo.deleted", "Photo", photo.Id, $"Deleted photo \"{photo.OriginalFileName}\"", ct);
        await db.SaveChangesAsync(ct);
        store.Delete(photo.FileName, photo.ThumbnailFileName);
        await notifier.NotifyAsync(ChangeTopics.Photos);
    }

    /// <summary>Path and content type of the full image or its thumbnail.</summary>
    public async Task<(string Path, string ContentType)> GetFileAsync(Guid id, bool thumbnail, CancellationToken ct)
    {
        var photo = await db.Set<Photo>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Photo not found.");
        var path = store.GetPath(thumbnail ? photo.ThumbnailFileName : photo.FileName)
            ?? throw new NotFoundException("Photo file is missing.");
        return (path, thumbnail ? "image/jpeg" : photo.ContentType);
    }

    /// <summary>The uploader or any parent may edit/delete a photo.</summary>
    private async Task<Photo> RequireEditableAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var photo = await db.Set<Photo>().FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Photo not found.");
        if (!user.IsParent && photo.UploadedByUserId != user.Id)
            throw new ForbiddenException("Only the person who uploaded this photo or a parent can change it.");
        return photo;
    }

    private async Task<string?> UploaderNameAsync(Photo photo, CancellationToken ct) =>
        photo.UploadedByUserId is null
            ? null
            : await db.Set<User>().Where(u => u.Id == photo.UploadedByUserId).Select(u => u.Name).FirstOrDefaultAsync(ct);

    private static PhotoDto ToDto(Photo p, string? uploaderName) =>
        new(p.Id, p.Caption, p.Width, p.Height, p.TakenAt, p.IncludeInScreensaver, p.UploadedByUserId, uploaderName,
            p.UploadedAtUtc, p.OriginalFileName, p.SizeBytes);
}
