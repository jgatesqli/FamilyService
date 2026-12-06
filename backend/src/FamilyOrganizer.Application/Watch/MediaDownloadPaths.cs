using FamilyOrganizer.Domain.Watch;

namespace FamilyOrganizer.Application.Watch;

/// <summary>Where a download's files go (paths relative to the media folder, always with forward slashes).</summary>
public record MediaDownloadPlan(IReadOnlyList<(string FileName, string RelativePath)> Files, string RelativePath);

/// <summary>Folder layout for downloads, following Jellyfin's naming so it recognizes them (pure, unit-tested).</summary>
public static class MediaDownloadPaths
{
    /// <summary>
    /// Movies: "Movies/The General (1926)/The General (1926).mp4".
    /// Music: "Music/Grateful Dead/Live at Barton Hall (1977)/gd77-05-08d1t01.mp3"; the tracks keep the Archive's
    /// file names, and Jellyfin reads titles and track numbers from their tags.
    /// </summary>
    public static MediaDownloadPlan Plan(MediaDownload d)
    {
        if (d.Kind == MediaDownloadKind.Movie)
        {
            var folder = FreeMovieRules.FolderName(d.Title, d.Year);
            var file = d.FileNames.Single();
            var path = $"Movies/{folder}/{folder}{Path.GetExtension(file).ToLowerInvariant()}";
            return new MediaDownloadPlan([(file, path)], path);
        }

        var artist = FreeMovieRules.SafeName(string.IsNullOrWhiteSpace(d.Artist) ? "Various Artists" : d.Artist, 80);
        var album = $"Music/{artist}/{FreeMovieRules.FolderName(d.Title, d.Year)}";
        var files = d.FileNames.Select(f => (f, $"{album}/{FreeMovieRules.SafeName(Path.GetFileName(f), 150)}")).ToList();
        return new MediaDownloadPlan(files, album);
    }
}
