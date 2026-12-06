using System.Text.RegularExpressions;

namespace FamilyOrganizer.Application.Watch;

public record WatchItemDto(
    string Id,
    string Name,
    string Type,
    int? Year,
    string? Overview,
    string? Rating,
    int? RuntimeMinutes,
    double? CommunityRating,
    string? PosterUrl,
    string? BackdropUrl,
    double? PlayedPercent,
    bool Played,
    long? ResumeTicks,
    string? SeriesId,
    string? SeriesName,
    int? Season,
    int? Episode,
    IReadOnlyList<string> Genres);

public record WatchProgramDto(string Name, DateTime? StartUtc, DateTime? EndUtc, string? Overview);

public record WatchChannelDto(string Id, string Name, string? Number, string? LogoUrl, WatchProgramDto? Now);

public record WatchHomeDto(
    IReadOnlyList<WatchItemDto> Resume,
    IReadOnlyList<WatchItemDto> NextUp,
    IReadOnlyList<WatchItemDto> LatestMovies,
    IReadOnlyList<WatchItemDto> LatestShows,
    IReadOnlyList<WatchChannelDto> LiveNow,
    bool LiveTvAllowed);

public record WatchPageDto(IReadOnlyList<WatchItemDto> Items, int Total);

public record WatchSeasonDto(string Id, string Name, int? Number);

public record WatchItemDetailDto(WatchItemDto Item, IReadOnlyList<WatchSeasonDto> Seasons);

public record WatchSubtitleDto(string Label, string? Language, string Url);

/// <summary>Everything the player needs. Url points at the app's media proxy (never at Jellyfin directly).</summary>
public record WatchPlayDto(
    string ItemId,
    string Title,
    string? Subtitle,
    string Url,
    bool IsHls,
    bool IsLive,
    string PlayMethod,
    string MediaSourceId,
    string? PlaySessionId,
    string? LiveStreamId,
    long StartTicks,
    long? DurationTicks,
    IReadOnlyList<WatchSubtitleDto> Subtitles,
    string? ImageUrl = null);

/// <summary>Resume: start where this viewer stopped last time; otherwise at StartTicks (default the beginning).</summary>
public record PlayRequest(long? StartTicks, bool Resume = false);

/// <summary>Playback progress from the player (also used for "stopped").</summary>
public record PlaybackReport(
    string ItemId,
    string MediaSourceId,
    string? PlaySessionId,
    string? LiveStreamId,
    long PositionTicks,
    bool IsPaused,
    string PlayMethod);

/// <summary>Which Jellyfin URLs the browser may fetch through the app, and how they're rewritten.</summary>
public static partial class WatchUrls
{
    /// <summary>Path prefix of the app's media proxy.</summary>
    public const string ProxyPrefix = "/api/watch/media";

    // Video/audio streams and HLS playlists/segments, subtitles (under /Videos), live stream files and item images.
    [GeneratedRegex(@"^(videos|audio)/[0-9a-f-]{32,36}/[A-Za-z0-9._/-]+$|^livetv/livestreamfiles/[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$|^items/[0-9a-f-]{32,36}/images/[a-z]+(/\d+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex AllowedPath();

    [GeneratedRegex(@"^items/[0-9a-f-]{32,36}/images/", RegexOptions.IgnoreCase)]
    private static partial Regex ImagePath();

    /// <summary>True for Jellyfin paths (without the leading slash) the browser may fetch through the proxy.</summary>
    public static bool IsAllowed(string path) => !path.Contains("..") && AllowedPath().IsMatch(path);

    /// <summary>Images need no Jellyfin login.</summary>
    public static bool IsImage(string path) => ImagePath().IsMatch(path);

    /// <summary>
    /// Removes Jellyfin tokens from a query string. The proxy adds the viewer's token as a header instead, and since
    /// HLS playlists repeat their request's query string in the URLs they list, tokens never reach the browser.
    /// </summary>
    public static string StripTokens(string query)
    {
        if (string.IsNullOrEmpty(query)) return "";
        var parts = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p =>
            {
                var key = p.Split('=', 2)[0];
                return !key.Equals("ApiKey", StringComparison.OrdinalIgnoreCase) && !key.Equals("api_key", StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }

    /// <summary>A Jellyfin URL ("/videos/...?...") as a proxy URL for the browser.</summary>
    public static string ToProxy(string jellyfinPathAndQuery)
    {
        var q = jellyfinPathAndQuery.IndexOf('?');
        var path = q < 0 ? jellyfinPathAndQuery : jellyfinPathAndQuery[..q];
        var query = q < 0 ? "" : StripTokens(jellyfinPathAndQuery[q..]);
        return ProxyPrefix + "/" + path.TrimStart('/') + query;
    }

    public static string Image(string itemId, string type, string? tag, int maxWidth) =>
        $"{ProxyPrefix}/Items/{itemId}/Images/{type}?maxWidth={maxWidth}&quality=90" + (tag is null ? "" : $"&tag={tag}");
}
