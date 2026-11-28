using System.Globalization;

namespace FamilyOrganizer.Application.Photos;

public record PhotoDto(
    Guid Id,
    string? Caption,
    int Width,
    int Height,
    DateTime? TakenAt,
    bool IncludeInScreensaver,
    Guid? UploadedByUserId,
    string? UploadedByName,
    DateTime UploadedAtUtc,
    string OriginalFileName,
    long SizeBytes);

public record PhotoPage(IReadOnlyList<PhotoDto> Items, int Total);

public record ScreensaverPhotoDto(Guid Id, int Width, int Height, string? Caption);

public record UpdatePhotoRequest(string? Caption, bool IncludeInScreensaver);

/// <summary>Result for one uploaded file: either the saved photo or an error message.</summary>
public record PhotoUploadResult(string FileName, PhotoDto? Photo, string? Error);

/// <summary>A file received from the client.</summary>
public record PhotoUpload(string FileName, long Length, Func<Stream> OpenReadStream);

/// <summary>A processed image written to photo storage.</summary>
public record StoredPhoto(
    string FileName,
    string ThumbnailFileName,
    string ContentType,
    long SizeBytes,
    int Width,
    int Height,
    DateTime? TakenAt);

/// <summary>Decodes, normalizes (orientation, size, metadata) and stores photos; implemented with Magick.NET.</summary>
public interface IPhotoStore
{
    /// <summary>Processes and stores an image. Throws <see cref="Common.ValidationException"/> for unsupported or corrupt files.</summary>
    Task<StoredPhoto> SaveAsync(Stream input, string originalFileName, CancellationToken ct);

    /// <summary>Full path of a stored file, or null if it doesn't exist.</summary>
    string? GetPath(string fileName);

    void Delete(params string[] fileNames);
}

/// <summary>Pure rules for photo uploads (kept separate so they're easy to test).</summary>
public static class PhotoRules
{
    public const long MaxFileBytes = 25L * 1024 * 1024;
    public const int MaxLongSide = 3840;
    public const int ThumbnailSize = 480;
    public const int JpegQuality = 88;
    public const int MaxCaptionLength = 300;

    public static readonly IReadOnlySet<string> AllowedExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".heic", ".heif" };

    public static bool IsAllowedExtension(string? fileName) =>
        !string.IsNullOrEmpty(fileName) && AllowedExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>Size that fits within <paramref name="maxLongSide"/> keeping the aspect ratio; never upscales.</summary>
    public static (int Width, int Height) FitWithin(int width, int height, int maxLongSide)
    {
        if (width <= 0 || height <= 0) return (width, height);
        var longSide = Math.Max(width, height);
        if (longSide <= maxLongSide) return (width, height);
        var scale = (double)maxLongSide / longSide;
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }

    /// <summary>Parses an EXIF date ("yyyy:MM:dd HH:mm:ss"). Returns null for missing or invalid values.</summary>
    public static DateTime? ParseExifDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim().TrimEnd('\0');
        string[] formats = ["yyyy:MM:dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy:MM:dd HH:mm", "yyyy-MM-ddTHH:mm:ss"];
        if (DateTime.TryParseExact(trimmed, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date.Year > 1900)
            return DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
        return null;
    }

    public static string? NormalizeCaption(string? caption)
    {
        caption = caption?.Trim();
        if (string.IsNullOrEmpty(caption)) return null;
        if (caption.Length > MaxCaptionLength) throw new Common.ValidationException($"Caption is too long (max {MaxCaptionLength} characters).");
        return caption;
    }
}
