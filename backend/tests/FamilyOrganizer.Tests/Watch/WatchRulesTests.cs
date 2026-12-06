using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Infrastructure.Watch;

namespace FamilyOrganizer.Tests.Watch;

public class WatchUrlsTests
{
    private const string Id = "0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData($"videos/{Id}/master.m3u8")]
    [InlineData($"Videos/{Id}/hls1/main/12.ts")]
    [InlineData($"videos/{Id}/stream")]
    [InlineData($"Videos/{Id}/{Id}/Subtitles/2/0/Stream.vtt")]
    [InlineData($"Items/{Id}/Images/Primary")]
    [InlineData($"Items/{Id}/Images/Backdrop/0")]
    [InlineData("LiveTv/LiveStreamFiles/abc123/stream.ts")]
    public void Allows_media_paths(string path) => Assert.True(WatchUrls.IsAllowed(path));

    [Theory]
    [InlineData("Users")]
    [InlineData("System/Configuration")]
    [InlineData($"Items/{Id}")]
    [InlineData($"Items/{Id}/PlaybackInfo")]
    [InlineData($"videos/{Id}/../../Users")]
    [InlineData("Auth/Keys")]
    [InlineData("videos/not-an-id/stream")]
    public void Rejects_api_paths(string path) => Assert.False(WatchUrls.IsAllowed(path));

    [Fact]
    public void Only_item_images_skip_the_viewer_login()
    {
        Assert.True(WatchUrls.IsImage($"Items/{Id}/Images/Primary"));
        Assert.False(WatchUrls.IsImage($"videos/{Id}/master.m3u8"));
    }

    [Theory]
    [InlineData("?a=1&ApiKey=secret&b=2", "?a=1&b=2")]
    [InlineData("?api_key=secret", "")]
    [InlineData("?APIKEY=x&MediaSourceId=m", "?MediaSourceId=m")]
    [InlineData("", "")]
    public void Strips_tokens(string query, string expected) => Assert.Equal(expected, WatchUrls.StripTokens(query));

    [Fact]
    public void Transcoding_urls_become_proxy_urls_without_the_token()
    {
        var url = WatchUrls.ToProxy($"/videos/{Id}/master.m3u8?DeviceId=d&MediaSourceId=m&ApiKey=secret");
        Assert.Equal($"/api/watch/media/videos/{Id}/master.m3u8?DeviceId=d&MediaSourceId=m", url);
    }
}

public class FreeMovieRulesTests
{
    [Theory]
    [InlineData("TheGeneral1926", true)]
    [InlineData("night_of_the_living_dead", true)]
    [InlineData("a.b-c_d", true)]
    [InlineData("../etc", false)]
    [InlineData("has space", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Validates_identifiers(string? id, bool valid) => Assert.Equal(valid, FreeMovieRules.IsValidIdentifier(id));

    [Fact]
    public void Picks_the_full_quality_h264_mp4()
    {
        var files = new[]
        {
            new ArchiveFile("movie.mpeg", "MPEG2", 900_000_000, 4000, 480),
            new ArchiveFile("movie_512kb.mp4", "512Kb MPEG4", 200_000_000, 4000, 240),
            new ArchiveFile("movie.mp4", "h.264", 500_000_000, 4000, 480),
            new ArchiveFile("movie.ogv", "Ogg Video", 300_000_000, 4000, 480),
        };
        Assert.Equal("movie.mp4", FreeMovieRules.PickPlayableFile(files)?.Name);
    }

    [Fact]
    public void Falls_back_to_the_small_mp4_and_ignores_files_in_subfolders()
    {
        var files = new[]
        {
            new ArchiveFile("extras/movie.mp4", "h.264", 1, null, null),
            new ArchiveFile("movie_512kb.mp4", "512Kb MPEG4", 2, null, null),
        };
        Assert.Equal("movie_512kb.mp4", FreeMovieRules.PickPlayableFile(files)?.Name);
        Assert.Null(FreeMovieRules.PickPlayableFile([new ArchiveFile("movie.ogv", "Ogg Video", 1, null, null)]));
    }

    [Theory]
    [InlineData("The General", 1926, "The General (1926)")]
    [InlineData("Nosferatu: A Symphony of Horror", 1922, "Nosferatu A Symphony of Horror (1922)")]
    [InlineData("What? / Why*  ", null, "What Why")]
    [InlineData("...", null, "Untitled")]
    public void Makes_safe_folder_names(string title, int? year, string expected) =>
        Assert.Equal(expected, FreeMovieRules.FolderName(title, year));

    [Theory]
    [InlineData("His Girl Friday", "his-girl-friday-1940_202507", 1940)]
    [InlineData("The General 1926", "TheGeneral1926", 1926)]
    [InlineData("Plan 9", "plan9_202501", null)]
    public void Guesses_missing_years(string title, string identifier, int? expected) =>
        Assert.Equal(expected, FreeMovieRules.GuessYear(title, identifier));

    [Fact]
    public void Turns_html_descriptions_into_text()
    {
        Assert.Equal("A silent comedy & more.", FreeMovieRules.PlainText("<p>A <b>silent</b> comedy &amp; more.</p>"));
        Assert.Null(FreeMovieRules.PlainText("  "));
        Assert.EndsWith("…", FreeMovieRules.PlainText(new string('a', 50), 10));
    }
}

public class InternetArchiveParseTests
{
    [Fact]
    public void Parses_search_results()
    {
        const string json = """
            {"responseHeader":{"status":0},"response":{"numFound":30693,"start":0,"docs":[
              {"identifier":"TheGeneral1926","title":"The General","year":"1926","downloads":123456,"description":["A <i>classic</i>"]},
              {"identifier":"no year","title":"Bad id"},
              {"identifier":"Plan9","title":"Plan 9 from Outer Space","downloads":99}
            ]}}
            """;
        var result = InternetArchiveClient.ParseSearch(json);
        Assert.Equal(30693, result.Total);
        Assert.Equal(["TheGeneral1926", "Plan9"], result.Docs.Select(d => d.Identifier));
        Assert.Equal(1926, result.Docs[0].Year);
        Assert.Equal(123456, result.Docs[0].Downloads);
        Assert.Equal("A <i>classic</i>", result.Docs[0].Description);
        Assert.Null(result.Docs[1].Year);
    }

    [Fact]
    public void Parses_item_metadata_with_string_numbers()
    {
        const string json = """
            {"metadata":{"identifier":"TheGeneral1926","title":"The General","date":"1926-12-31","licenseurl":"http://creativecommons.org/publicdomain/mark/1.0/"},
             "files":[{"name":"TheGeneral1926.mp4","format":"h.264","size":"512000000","length":"4520.5","height":"480"}]}
            """;
        var item = InternetArchiveClient.ParseItem(json)!;
        Assert.Equal(1926, item.Year);
        Assert.False(item.IsDark);
        Assert.Equal("http://creativecommons.org/publicdomain/mark/1.0/", item.LicenseUrl);
        var file = Assert.Single(item.Files);
        Assert.Equal(512000000, file.Size);
        Assert.Equal(4520.5, file.LengthSeconds);
        Assert.Equal(480, file.Height);
    }

    [Fact]
    public void Dark_and_missing_items()
    {
        Assert.True(InternetArchiveClient.ParseItem("""{"is_dark":true,"metadata":{"identifier":"x"}}""")!.IsDark);
        Assert.Null(InternetArchiveClient.ParseItem("{}"));
    }

    [Fact]
    public void Search_terms_are_reduced_to_words()
    {
        var url = InternetArchiveClient.BuildSearchUrl(FreeMovieRules.Query, "plan 9 (OR) \"space\"", 2, 24);
        Assert.Contains(Uri.EscapeDataString($"collection:feature_films AND mediatype:movies AND NOT {FreeMovieRules.FamilyFilter} AND (plan 9 OR space)"), url);
        Assert.Contains("&rows=24&page=2", url);
        Assert.DoesNotContain("sort", url);
        Assert.Contains("sort[]=downloads+desc", InternetArchiveClient.BuildSearchUrl(FreeMovieRules.Query, null, 1, 24));
    }

    [Theory]
    [InlineData("240.9", 240.9)]
    [InlineData("06:21", 381.0)]
    [InlineData("1:02:03", 3723.0)]
    [InlineData("", null)]
    [InlineData("n/a", null)]
    public void Parses_file_lengths(string length, double? seconds) => Assert.Equal(seconds, InternetArchiveClient.Seconds(length));

    [Fact]
    public void Reads_collections_and_audio_tags()
    {
        const string json = """
            {"metadata":{"identifier":"gd77","title":"Grateful Dead Live at Barton Hall","creator":"Grateful Dead","date":"1977-05-08",
                         "collection":["GratefulDead","etree","stream_only"]},
             "files":[{"name":"gd77d1t01.mp3","format":"VBR MP3","title":"Minglewood Blues","track":"1","creator":"Grateful Dead","length":"06:21"}]}
            """;
        var item = InternetArchiveClient.ParseItem(json)!;
        Assert.True(item.StreamOnly);
        Assert.Equal("Grateful Dead", item.Creator);
        Assert.Equal(1977, item.Year);
        var file = Assert.Single(item.Files);
        Assert.Equal(("Minglewood Blues", "1", 381.0), (file.Title, file.Track, file.LengthSeconds));
        Assert.False(InternetArchiveClient.ParseItem("""{"metadata":{"identifier":"x","collection":"netlabels"}}""")!.StreamOnly);
    }
}

public class WatchMappingTests
{
    [Fact]
    public void Maps_an_episode_with_series_images_and_progress()
    {
        var item = JsonNode.Parse("""
            {"Id":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","Name":"Pilot","Type":"Episode","SeriesId":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
             "SeriesName":"Show","ParentIndexNumber":1,"IndexNumber":3,"SeriesPrimaryImageTag":"t1","ImageTags":{},
             "RunTimeTicks":18000000000,"Genres":["Comedy"],
             "UserData":{"PlaybackPositionTicks":6000000000,"PlayedPercentage":33.3,"Played":false}}
            """)!.AsObject();
        var dto = WatchService.MapItem(item);
        Assert.Equal("/api/watch/media/Items/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/Images/Primary?maxWidth=400&quality=90&tag=t1", dto.PosterUrl);
        Assert.Equal(30, dto.RuntimeMinutes);
        Assert.Equal(6000000000, dto.ResumeTicks);
        Assert.Equal((1, 3), (dto.Season, dto.Episode));
        Assert.Equal(["Comedy"], dto.Genres);
    }

    [Fact]
    public void Maps_a_channel_with_its_current_program()
    {
        var channel = JsonNode.Parse("""
            {"Id":"cccccccccccccccccccccccccccccccc","Name":"News 24","ChannelNumber":"5","ImageTags":{"Primary":"logo"},
             "CurrentProgram":{"Name":"Evening News","StartDate":"2026-12-06T18:00:00.0000000Z","EndDate":"2026-12-06T19:00:00.0000000Z"}}
            """)!.AsObject();
        var dto = WatchService.MapChannel(channel);
        Assert.Equal("5", dto.Number);
        Assert.NotNull(dto.LogoUrl);
        Assert.Equal("Evening News", dto.Now?.Name);
        Assert.Equal(new DateTime(2026, 12, 6, 18, 0, 0, DateTimeKind.Utc), dto.Now?.StartUtc);
    }

    [Fact]
    public void Playlist_names_come_from_the_url()
    {
        Assert.Equal("us", WatchSetupService.PlaylistName("https://iptv-org.github.io/iptv/countries/us.m3u"));
        Assert.Equal("Channels", WatchSetupService.PlaylistName("https://example.com/"));
    }

    [Fact]
    public void Rating_limits()
    {
        Assert.True(WatchRatings.IsValid(null));
        Assert.True(WatchRatings.IsValid(13));
        Assert.False(WatchRatings.IsValid(12));
    }
}
