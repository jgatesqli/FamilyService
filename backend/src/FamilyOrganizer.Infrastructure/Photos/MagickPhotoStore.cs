using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Photos;
using ImageMagick;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Infrastructure.Photos;

/// <summary>
/// Stores photos on disk (StorageOptions.PhotosPath). Every upload is decoded and re-encoded with Magick.NET:
/// orientation is applied, HEIC/HEIF becomes JPEG, very large images are downscaled, EXIF/XMP/IPTC metadata
/// (including GPS location) is removed, and a JPEG thumbnail is generated.
/// </summary>
[Service(ServiceLifetime.Singleton)]
public class MagickPhotoStore(StorageOptions storage) : IPhotoStore
{
    private static readonly MagickFormat[] JpegFormats = [MagickFormat.Jpeg, MagickFormat.Jpg, MagickFormat.Pjpeg];
    private static readonly MagickFormat[] HeifFormats = [MagickFormat.Heic, MagickFormat.Heif];

    public async Task<StoredPhoto> SaveAsync(Stream input, string originalFileName, CancellationToken ct)
    {
        // Buffer the upload so Magick can detect the format (HEIC needs a seekable stream).
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        MagickImage image;
        try
        {
            image = new MagickImage(buffer);
        }
        catch (MagickException)
        {
            throw new ValidationException("This file isn't a supported image or is damaged.");
        }

        using (image)
        {
            var (outputFormat, extension, contentType) = OutputFor(image.Format);
            var takenAt = ReadTakenAt(image);

            image.AutoOrient();
            image.RemoveProfile("exif");
            image.RemoveProfile("xmp");
            image.RemoveProfile("iptc");
            image.RemoveProfile("8bim");

            var (width, height) = PhotoRules.FitWithin((int)image.Width, (int)image.Height, PhotoRules.MaxLongSide);
            if (width != image.Width || height != image.Height)
                image.Resize((uint)width, (uint)height);

            var id = Guid.NewGuid().ToString("N");
            var fileName = $"{id}{extension}";
            var thumbName = $"{id}_thumb.jpg";
            Directory.CreateDirectory(storage.PhotosPath);
            var path = Path.Combine(storage.PhotosPath, fileName);
            var thumbPath = Path.Combine(storage.PhotosPath, thumbName);

            try
            {
                image.Format = outputFormat;
                if (outputFormat == MagickFormat.Jpeg) image.Quality = PhotoRules.JpegQuality;
                await image.WriteAsync(path, ct);

                using var thumb = image.Clone();
                var (tw, th) = PhotoRules.FitWithin((int)thumb.Width, (int)thumb.Height, PhotoRules.ThumbnailSize);
                thumb.Thumbnail((uint)tw, (uint)th);
                if (thumb.HasAlpha)
                {
                    thumb.BackgroundColor = MagickColors.White;
                    thumb.Alpha(AlphaAction.Remove);
                }
                thumb.Format = MagickFormat.Jpeg;
                thumb.Quality = 80;
                await thumb.WriteAsync(thumbPath, ct);
            }
            catch
            {
                Delete(fileName, thumbName);
                throw;
            }

            return new StoredPhoto(fileName, thumbName, contentType, new FileInfo(path).Length, (int)image.Width, (int)image.Height, takenAt);
        }
    }

    public string? GetPath(string fileName)
    {
        if (string.IsNullOrEmpty(fileName) || fileName != Path.GetFileName(fileName)) return null;
        var path = Path.Combine(storage.PhotosPath, fileName);
        return File.Exists(path) ? path : null;
    }

    public void Delete(params string[] fileNames)
    {
        foreach (var name in fileNames)
        {
            var path = GetPath(name);
            if (path is null) continue;
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // Best effort; an orphaned file is harmless.
            }
        }
    }

    private static (MagickFormat Format, string Extension, string ContentType) OutputFor(MagickFormat format)
    {
        if (JpegFormats.Contains(format) || HeifFormats.Contains(format)) return (MagickFormat.Jpeg, ".jpg", "image/jpeg");
        if (format == MagickFormat.WebP) return (MagickFormat.WebP, ".webp", "image/webp");
        if (format.ToString().StartsWith("Png", StringComparison.Ordinal)) return (MagickFormat.Png, ".png", "image/png");
        throw new ValidationException("Only JPEG, PNG, WebP and HEIC photos are supported.");
    }

    private static DateTime? ReadTakenAt(MagickImage image)
    {
        var exif = image.GetExifProfile();
        if (exif is null) return null;
        return PhotoRules.ParseExifDate(exif.GetValue(ExifTag.DateTimeOriginal)?.Value)
            ?? PhotoRules.ParseExifDate(exif.GetValue(ExifTag.DateTimeDigitized)?.Value)
            ?? PhotoRules.ParseExifDate(exif.GetValue(ExifTag.DateTime)?.Value);
    }
}
