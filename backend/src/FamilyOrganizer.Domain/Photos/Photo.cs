using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Photos;

public class Photo : Entity
{
    /// <summary>Stored file name in the photo folder (HEIC uploads are converted to JPEG).</summary>
    public string FileName { get; set; } = "";
    public string ThumbnailFileName { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "image/jpeg";
    public long SizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string? Caption { get; set; }
    public DateTime? TakenAt { get; set; }
    public bool IncludeInScreensaver { get; set; } = true;
    public Guid? UploadedByUserId { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}
