using System.Net;
using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Music;
using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Domain.Watch;
using FamilyOrganizer.Infrastructure.Music;

namespace FamilyOrganizer.Tests.Music;

public class FreeMusicRulesTests
{
    [Fact]
    public void Picks_one_format_in_track_order()
    {
        var files = new[]
        {
            new ArchiveFile("t02.mp3", "VBR MP3", 2, 100, null, "Two", "2/3"),
            new ArchiveFile("t01.ogg", "Ogg Vorbis", 1, 100, null, "One", "1"),
            new ArchiveFile("t01.mp3", "VBR MP3", 1, 100, null, "One", "1/3"),
            new ArchiveFile("t10.mp3", "VBR MP3", 1, 100, null, "Ten", "10"),
            new ArchiveFile("t01.flac", "Flac", 9, 100, null, "One", "1"),
            new ArchiveFile("cover.jpg", "JPEG", 1, null, null),
        };
        Assert.Equal(["t01.mp3", "t02.mp3", "t10.mp3"], FreeMusicRules.PickTracks(files).Select(f => f.Name));
    }

    [Fact]
    public void Falls_back_to_ogg_and_skips_files_in_folders()
    {
        var files = new[]
        {
            new ArchiveFile("extra/b.mp3", "VBR MP3", 1, null, null),
            new ArchiveFile("b.ogg", "Ogg Vorbis", 1, null, null),
            new ArchiveFile("a.ogg", "Ogg Vorbis", 1, null, null),
        };
        Assert.Equal(["a.ogg", "b.ogg"], FreeMusicRules.PickTracks(files).Select(f => f.Name));
        Assert.Empty(FreeMusicRules.PickTracks([new ArchiveFile("a.flac", "Flac", 1, null, null)]));
    }

    [Theory]
    [InlineData("gd77-05-08d1t01.mp3", true)]
    [InlineData("01 Song.OGG", true)]
    [InlineData("../secret.mp3", false)]
    [InlineData("folder/a.mp3", false)]
    [InlineData("a.flac", false)]
    [InlineData(null, false)]
    public void Only_top_level_mp3_and_ogg_stream(string? name, bool ok) => Assert.Equal(ok, FreeMusicRules.IsTrackFile(name));

    [Theory]
    [InlineData("3", 3)]
    [InlineData("3/15", 3)]
    [InlineData(" 12 ", 12)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Reads_track_numbers(string? track, int? number) => Assert.Equal(number, FreeMusicRules.TrackNumber(track));

    [Fact]
    public void Netlabels_are_family_filtered_and_unknown_collections_rejected()
    {
        Assert.Contains(FreeMovieRules.FamilyFilter, FreeMusicRules.QueryFor("netlabels"));
        Assert.StartsWith("collection:etree", FreeMusicRules.QueryFor("live"));
        Assert.Throws<FamilyOrganizer.Application.Common.ValidationException>(() => FreeMusicRules.QueryFor("anything"));
    }
}

public class MediaDownloadPathsTests
{
    [Fact]
    public void Movies_get_one_named_folder()
    {
        var plan = MediaDownloadPaths.Plan(new MediaDownload { Kind = MediaDownloadKind.Movie, Title = "The General", Year = 1926, FileNames = ["TheGeneral.MP4"] });
        Assert.Equal("Movies/The General (1926)/The General (1926).mp4", plan.RelativePath);
        Assert.Equal(("TheGeneral.MP4", plan.RelativePath), Assert.Single(plan.Files));
    }

    [Fact]
    public void Albums_go_under_artist_and_keep_track_names()
    {
        var plan = MediaDownloadPaths.Plan(new MediaDownload
        {
            Kind = MediaDownloadKind.Music,
            Title = "Live at Barton Hall: 1977/05/08",
            Artist = "Grateful Dead",
            Year = 1977,
            FileNames = ["gd77d1t01.mp3", "gd77d1t02.mp3"],
        });
        Assert.Equal("Music/Grateful Dead/Live at Barton Hall 1977 05 08 (1977)", plan.RelativePath);
        Assert.Equal($"{plan.RelativePath}/gd77d1t02.mp3", plan.Files[1].RelativePath);
    }

    [Fact]
    public void Albums_without_an_artist()
    {
        var plan = MediaDownloadPaths.Plan(new MediaDownload { Kind = MediaDownloadKind.Music, Title = "Mix", FileNames = ["a.mp3"] });
        Assert.Equal("Music/Various Artists/Mix", plan.RelativePath);
    }
}

public class RadioTests
{
    [Fact]
    public void Parses_stations_and_skips_ones_without_a_web_address()
    {
        const string json = """
            [{"stationuuid":"d1a54d2e-623e-4970-ab11-35f7b56c5ec3","name":" Classic Vinyl HD ","url":"http://x/old","url_resolved":"https://icecast.walmradio.com:8443/classic",
              "favicon":"https://icecast.walmradio.com:8443/classic.jpg","tags":"jazz,swing","countrycode":"US","codec":"MP3","bitrate":320,"hls":0},
             {"stationuuid":"595687e1-9fa0-49d7-8cb7-d6ed63f6d8b3","name":"HLS one","url_resolved":"https://x/live.m3u8","favicon":"","codec":"UNKNOWN","bitrate":0,"hls":1},
             {"stationuuid":"11111111-1111-1111-1111-111111111111","name":"Bad","url_resolved":"ftp://x/a"}]
            """;
        var stations = RadioBrowserClient.ParseStations(json);
        Assert.Equal(2, stations.Count);
        Assert.Equal("Classic Vinyl HD", stations[0].Name);
        Assert.Equal("https://icecast.walmradio.com:8443/classic", stations[0].StreamUrl);
        Assert.True(stations[1].IsHls);
        Assert.Null(stations[1].IconUrl);
        Assert.Null(stations[1].Codec);

        var dto = RadioService.ToDto(stations[0], favorite: true);
        Assert.Equal("/api/music/radio/d1a54d2e-623e-4970-ab11-35f7b56c5ec3/icon", dto.IconUrl);
        Assert.Equal(["jazz", "swing"], dto.Tags);
        Assert.Null(RadioService.ToDto(stations[1], false).Bitrate);
    }

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.20.0.5", false)]
    [InlineData("192.168.1.50", false)]
    [InlineData("169.254.1.1", false)]
    [InlineData("100.101.102.103", false)]
    [InlineData("::1", false)]
    [InlineData("fd12::1", false)]
    [InlineData("::ffff:192.168.1.1", false)]
    public void Only_public_addresses_are_fetched(string ip, bool isPublic) => Assert.Equal(isPublic, RadioBrowserClient.IsPublic(IPAddress.Parse(ip)));
}

public class MusicMappingTests
{
    [Fact]
    public void Tracks_use_their_artists_and_album_art()
    {
        var track = JsonNode.Parse("""
            {"Id":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","Name":"Loser","Artists":["Grateful Dead"],"AlbumArtist":"GD","Album":"Cornell 77",
             "AlbumId":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","AlbumPrimaryImageTag":"t","ImageTags":{},"RunTimeTicks":5320000000,"IndexNumber":2,"ParentIndexNumber":1}
            """)!.AsObject();
        var dto = MusicService.MapTrack(track);
        Assert.Equal("Grateful Dead", dto.Artist);
        Assert.Equal(532, dto.DurationSeconds);
        Assert.Equal("/api/watch/media/Items/bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb/Images/Primary?maxWidth=300&quality=90&tag=t", dto.ImageUrl);

        track["Artists"] = new JsonArray();
        Assert.Equal("GD", MusicService.ArtistOf(track));
    }

    [Fact]
    public void Albums_use_their_first_album_artist()
    {
        var album = JsonNode.Parse("""
            {"Id":"cccccccccccccccccccccccccccccccc","Name":"Cornell 77","AlbumArtists":[{"Name":"Grateful Dead","Id":"dddddddddddddddddddddddddddddddd"}],
             "ProductionYear":1977,"ImageTags":{"Primary":"p"}}
            """)!.AsObject();
        var dto = MusicService.MapAlbum(album);
        Assert.Equal(("Grateful Dead", "dddddddddddddddddddddddddddddddd", 1977), (dto.Artist, dto.ArtistId, dto.Year));
        Assert.NotNull(dto.ImageUrl);
    }
}
