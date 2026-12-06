using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Application.Watch;

/// <summary>Browsing and playback in the Watch app. Every call runs as the viewer's own Jellyfin user, so their limits apply.</summary>
[Service]
public class WatchService(WatchProfileService profiles)
{
    private const long TicksPerMinute = 600_000_000;
    private const string ItemFields = "Overview,Genres";

    public async Task<WatchHomeDto> HomeAsync(CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        var u = s.UserId;
        var resume = GetItemsAsync(s, $"/UserItems/Resume?userId={u}&limit=12&mediaTypes=Video&fields={ItemFields}", ct);
        var nextUp = GetItemsAsync(s, $"/Shows/NextUp?userId={u}&limit=12&fields={ItemFields}", ct);
        var movies = GetItemsAsync(s, $"/Items?userId={u}&includeItemTypes=Movie&recursive=true&sortBy=DateCreated&sortOrder=Descending&limit=16&fields={ItemFields}", ct);
        var shows = GetItemsAsync(s, $"/Items?userId={u}&includeItemTypes=Series&recursive=true&sortBy=DateCreated&sortOrder=Descending&limit=16&fields={ItemFields}", ct);
        var live = s.Profile.AllowLiveTv ? ChannelsAsync(s, 12, ct) : Task.FromResult<IReadOnlyList<WatchChannelDto>>([]);
        await Task.WhenAll(resume, nextUp, movies, shows, live);
        return new WatchHomeDto(resume.Result, nextUp.Result, movies.Result, shows.Result, live.Result, s.Profile.AllowLiveTv);
    }

    /// <summary>Movies or shows, newest first or by name, optionally filtered by a search term.</summary>
    public async Task<WatchPageDto> LibraryAsync(string kind, string? search, string? sort, int skip, int take, CancellationToken ct)
    {
        var type = kind switch
        {
            "movies" => "Movie",
            "shows" => "Series",
            _ => throw new ValidationException("Unknown library."),
        };
        var (sortBy, order) = sort switch
        {
            "name" => ("SortName", "Ascending"),
            "rating" => ("CommunityRating,SortName", "Descending"),
            _ => ("DateCreated,SortName", "Descending"),
        };
        var s = await profiles.GetCurrentAsync(ct);
        var query = $"/Items?userId={s.UserId}&includeItemTypes={type}&recursive=true&sortBy={sortBy}&sortOrder={order}"
            + $"&startIndex={Math.Max(0, skip)}&limit={Math.Clamp(take, 1, 100)}&fields={ItemFields}&enableTotalRecordCount=true";
        if (!string.IsNullOrWhiteSpace(search)) query += $"&searchTerm={Uri.EscapeDataString(search.Trim())}";
        var result = await profiles.CallAsync(s, HttpMethod.Get, query, null, ct);
        return new WatchPageDto(result?["Items"].Objects().Select(MapItem).ToList() ?? [], result?["TotalRecordCount"].Int() ?? 0);
    }

    public async Task<WatchItemDetailDto> ItemAsync(string id, CancellationToken ct)
    {
        RequireId(id);
        var s = await profiles.GetCurrentAsync(ct);
        var item = await profiles.CallAsync(s, HttpMethod.Get, $"/Items/{id}?userId={s.UserId}", null, ct) as JsonObject
            ?? throw new NotFoundException();
        IReadOnlyList<WatchSeasonDto> seasons = [];
        if (item["Type"].Str() == "Series")
        {
            var result = await profiles.CallAsync(s, HttpMethod.Get, $"/Shows/{id}/Seasons?userId={s.UserId}", null, ct);
            seasons = result?["Items"].Objects()
                .Select(x => new WatchSeasonDto(x["Id"].Str() ?? "", x["Name"].Str() ?? "", x["IndexNumber"].Int()))
                .ToList() ?? [];
        }
        return new WatchItemDetailDto(MapItem(item), seasons);
    }

    public async Task<IReadOnlyList<WatchItemDto>> EpisodesAsync(string seriesId, string? seasonId, CancellationToken ct)
    {
        RequireId(seriesId);
        if (seasonId is not null) RequireId(seasonId);
        var s = await profiles.GetCurrentAsync(ct);
        var query = $"/Shows/{seriesId}/Episodes?userId={s.UserId}&fields={ItemFields}" + (seasonId is null ? "" : $"&seasonId={seasonId}");
        return await GetItemsAsync(s, query, ct);
    }

    public async Task<IReadOnlyList<WatchChannelDto>> LiveChannelsAsync(CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        if (!s.Profile.AllowLiveTv) throw new ForbiddenException("Live TV is turned off for you. Ask a parent.");
        return await ChannelsAsync(s, 3000, ct);
    }

    /// <summary>Starts playback: asks Jellyfin how this browser can play the item and reports the start.</summary>
    public async Task<WatchPlayDto> PlayAsync(string itemId, PlayRequest request, CancellationToken ct)
    {
        RequireId(itemId);
        var s = await profiles.GetCurrentAsync(ct);
        var item = await profiles.CallAsync(s, HttpMethod.Get, $"/Items/{itemId}?userId={s.UserId}", null, ct) as JsonObject
            ?? throw new NotFoundException();
        var isLive = item["Type"].Str() == "TvChannel";
        // Jellyfin hides channels from users without live TV access but still plays one by its id.
        if (isLive && !s.Profile.AllowLiveTv) throw new ForbiddenException("Live TV is turned off for you. Ask a parent.");
        var startTicks = isLive ? 0 : Math.Max(0, (request.Resume ? item["UserData"]?["PlaybackPositionTicks"].Long() : request.StartTicks) ?? 0);

        var info = await profiles.CallAsync(s, HttpMethod.Post, $"/Items/{itemId}/PlaybackInfo?userId={s.UserId}", new
        {
            UserId = s.UserId,
            // The player seeks to the start position itself; Jellyfin restarts any conversion from there.
            MaxStreamingBitrate = BrowserProfile.MaxBitrate,
            AutoOpenLiveStream = true,
            EnableDirectPlay = true,
            EnableDirectStream = true,
            EnableTranscoding = true,
            AllowVideoStreamCopy = true,
            AllowAudioStreamCopy = true,
            DeviceProfile = BrowserProfile.Value,
        }, ct);

        var source = info?["MediaSources"].Objects().FirstOrDefault()
            ?? throw new AppException(422, info?["ErrorCode"].Str() == "NotAllowed" ? "You're not allowed to watch this." : "This can't be played right now.");
        var sourceId = source["Id"].Str() ?? itemId;
        var playSessionId = info?["PlaySessionId"].Str();
        var liveStreamId = source["LiveStreamId"].Str();

        var isAudio = item["MediaType"].Str() == "Audio";
        string url, method;
        if (source["SupportsDirectPlay"].Bool() == true && source["IsRemote"].Bool() != true)
        {
            var kind = isAudio ? "Audio" : "Videos";
            url = WatchUrls.ToProxy($"/{kind}/{itemId}/stream?static=true&mediaSourceId={sourceId}&playSessionId={playSessionId}&deviceId={s.Auth.DeviceId}");
            method = "DirectPlay";
        }
        else if (source["TranscodingUrl"].Str() is { } transcodingUrl)
        {
            url = WatchUrls.ToProxy(transcodingUrl);
            method = "Transcode";
        }
        else
        {
            throw new AppException(422, "This can't be played in a browser.");
        }

        var subtitles = source["MediaStreams"].Objects()
            .Where(m => m["Type"].Str() == "Subtitle" && m["DeliveryMethod"].Str() == "External" && m["DeliveryUrl"].Str() is not null)
            .Select(m => new WatchSubtitleDto(m["DisplayTitle"].Str() ?? m["Language"].Str() ?? "Subtitles", m["Language"].Str(), WatchUrls.ToProxy(m["DeliveryUrl"].Str()!)))
            .ToList();

        await profiles.CallAsync(s, HttpMethod.Post, "/Sessions/Playing", new
        {
            ItemId = itemId,
            MediaSourceId = sourceId,
            PlaySessionId = playSessionId,
            LiveStreamId = liveStreamId,
            PositionTicks = startTicks,
            PlayMethod = method,
            CanSeek = !isLive,
            IsPaused = false,
        }, ct);

        var mapped = MapItem(item);
        var subtitle = mapped.Type == "Episode"
            ? $"{mapped.SeriesName} · S{mapped.Season}:E{mapped.Episode}"
            : isAudio ? string.Join(" · ", new[] { Music.MusicService.ArtistOf(item), item["Album"].Str() }.Where(x => !string.IsNullOrEmpty(x)))
            : isLive ? item["CurrentProgram"]?["Name"].Str() : mapped.Year?.ToString();
        var image = isAudio ? Music.MusicService.TrackImageUrl(item, 600) : mapped.PosterUrl;
        return new WatchPlayDto(itemId, mapped.Name, subtitle, url, url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase), isLive, method,
            sourceId, playSessionId, liveStreamId, startTicks, isLive ? null : source["RunTimeTicks"].Long(), subtitles, image);
    }

    public async Task ReportProgressAsync(PlaybackReport report, CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        await profiles.CallAsync(s, HttpMethod.Post, "/Sessions/Playing/Progress", ToJellyfin(report), ct);
    }

    /// <summary>Saves the position (for "continue watching") and stops any transcode or live stream.</summary>
    public async Task ReportStoppedAsync(PlaybackReport report, CancellationToken ct)
    {
        var s = await profiles.GetCurrentAsync(ct);
        await profiles.CallAsync(s, HttpMethod.Post, "/Sessions/Playing/Stopped", ToJellyfin(report), ct);
        if (report.PlaySessionId is { } ps)
        {
            try
            {
                await profiles.CallAsync(s, HttpMethod.Delete,
                    $"/Videos/ActiveEncodings?deviceId={Uri.EscapeDataString(s.Auth.DeviceId)}&playSessionId={Uri.EscapeDataString(ps)}", null, ct);
            }
            catch (JellyfinRequestException)
            {
                // Nothing was transcoding.
            }
        }
    }

    private static object ToJellyfin(PlaybackReport r)
    {
        RequireId(r.ItemId);
        return new
        {
            r.ItemId,
            r.MediaSourceId,
            r.PlaySessionId,
            r.LiveStreamId,
            PositionTicks = Math.Max(0, r.PositionTicks),
            r.IsPaused,
            PlayMethod = r.PlayMethod is "DirectPlay" or "DirectStream" or "Transcode" ? r.PlayMethod : "Transcode",
            CanSeek = r.LiveStreamId is null,
        };
    }

    private async Task<IReadOnlyList<WatchItemDto>> GetItemsAsync(WatchSession s, string query, CancellationToken ct)
    {
        var result = await profiles.CallAsync(s, HttpMethod.Get, query, null, ct);
        // Some endpoints (Items/Latest) return a bare array, the rest a { Items } page.
        var items = result is JsonArray ? result.Objects() : result?["Items"].Objects() ?? [];
        return items.Select(MapItem).ToList();
    }

    private async Task<IReadOnlyList<WatchChannelDto>> ChannelsAsync(WatchSession s, int limit, CancellationToken ct)
    {
        var result = await profiles.CallAsync(s, HttpMethod.Get,
            $"/LiveTv/Channels?userId={s.UserId}&addCurrentProgram=true&enableImages=true&limit={limit}&fields=Overview", null, ct);
        return result?["Items"].Objects().Select(MapChannel).ToList() ?? [];
    }

    public static WatchChannelDto MapChannel(JsonObject c)
    {
        var id = c["Id"].Str() ?? "";
        var logoTag = c["ImageTags"]?["Primary"].Str();
        WatchProgramDto? now = c["CurrentProgram"] is JsonObject p
            ? new WatchProgramDto(p["Name"].Str() ?? "", p["StartDate"].Utc(), p["EndDate"].Utc(), p["Overview"].Str())
            : null;
        return new WatchChannelDto(id, c["Name"].Str() ?? "", c["ChannelNumber"].Str() ?? c["Number"].Str(),
            logoTag is null ? null : WatchUrls.Image(id, "Primary", logoTag, 200), now);
    }

    public static WatchItemDto MapItem(JsonObject i)
    {
        var id = i["Id"].Str() ?? "";
        var type = i["Type"].Str() ?? "";
        var seriesId = i["SeriesId"].Str();

        var primaryTag = i["ImageTags"]?["Primary"].Str();
        var poster = primaryTag is not null
            ? WatchUrls.Image(id, "Primary", primaryTag, 400)
            : seriesId is not null && i["SeriesPrimaryImageTag"].Str() is { } seriesTag ? WatchUrls.Image(seriesId, "Primary", seriesTag, 400) : null;

        var backdropTag = i["BackdropImageTags"]?.AsArray().FirstOrDefault().Str();
        var backdrop = backdropTag is not null
            ? WatchUrls.Image(id, "Backdrop/0", backdropTag, 1280)
            : i["ParentBackdropItemId"].Str() is { } parent && i["ParentBackdropImageTags"]?.AsArray().FirstOrDefault().Str() is { } parentTag
                ? WatchUrls.Image(parent, "Backdrop/0", parentTag, 1280)
                : null;

        var userData = i["UserData"];
        var resume = userData?["PlaybackPositionTicks"].Long();
        return new WatchItemDto(
            id,
            i["Name"].Str() ?? "",
            type,
            i["ProductionYear"].Int(),
            i["Overview"].Str(),
            i["OfficialRating"].Str(),
            i["RunTimeTicks"].Long() is { } ticks ? (int)Math.Round(ticks / (double)TicksPerMinute) : null,
            i["CommunityRating"].Double(),
            poster,
            backdrop,
            userData?["PlayedPercentage"].Double(),
            userData?["Played"].Bool() ?? false,
            resume > 0 ? resume : null,
            seriesId,
            i["SeriesName"].Str(),
            i["ParentIndexNumber"].Int(),
            i["IndexNumber"].Int(),
            i["Genres"] is JsonArray genres ? genres.Select(g => g.Str()).OfType<string>().ToList() : []);
    }

    private static void RequireId(string id)
    {
        if (!Guid.TryParse(id, out _)) throw new NotFoundException();
    }
}

/// <summary>
/// What a web browser can play, sent to Jellyfin so it decides between playing the file as is and converting it.
/// MP4/WebM with H.264/VP9 and AAC/MP3/Opus play directly; anything else is converted to HLS (H.264 + AAC),
/// copying the streams when they're already compatible.
/// </summary>
public static class BrowserProfile
{
    public const int MaxBitrate = 40_000_000;

    public static readonly object Value = new
    {
        Name = "Family Hub browser",
        MaxStreamingBitrate = MaxBitrate,
        MaxStaticBitrate = 100_000_000,
        DirectPlayProfiles = new object[]
        {
            new { Container = "mp4,m4v", Type = "Video", VideoCodec = "h264", AudioCodec = "aac,mp3" },
            new { Container = "webm", Type = "Video", VideoCodec = "vp8,vp9,av1", AudioCodec = "vorbis,opus" },
            new { Container = "mp3", Type = "Audio" },
            new { Container = "m4a,mp4", Type = "Audio", AudioCodec = "aac" },
            new { Container = "flac", Type = "Audio" },
            new { Container = "webm,ogg", Type = "Audio", AudioCodec = "vorbis,opus" },
        },
        TranscodingProfiles = new object[]
        {
            new { Container = "ts", Type = "Video", VideoCodec = "h264", AudioCodec = "aac", Protocol = "hls", Context = "Streaming", MinSegments = 1, BreakOnNonKeyFrames = true },
            new { Container = "mp3", Type = "Audio", AudioCodec = "mp3", Protocol = "http", Context = "Streaming" },
        },
        ContainerProfiles = Array.Empty<object>(),
        CodecProfiles = Array.Empty<object>(),
        SubtitleProfiles = new object[]
        {
            new { Format = "vtt", Method = "External" },
            new { Format = "ass", Method = "Encode" },
            new { Format = "ssa", Method = "Encode" },
            new { Format = "pgssub", Method = "Encode" },
        },
    };
}
