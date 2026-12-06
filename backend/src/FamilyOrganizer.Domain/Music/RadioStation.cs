using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Music;

/// <summary>
/// A family favorite internet radio station, saved from the radio-browser.info directory. Shared by everyone, and
/// kept here so favorites still play if the directory is unreachable.
/// </summary>
public class RadioStation : Entity
{
    /// <summary>The station's id in radio-browser.info.</summary>
    public string StationUuid { get; set; } = "";
    public string Name { get; set; } = "";
    public string StreamUrl { get; set; } = "";
    public string? IconUrl { get; set; }
    public string? Tags { get; set; }
    public string? CountryCode { get; set; }
    public string? Codec { get; set; }
    public int? Bitrate { get; set; }
    public Guid AddedByUserId { get; set; }
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
}
