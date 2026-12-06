using System.Collections.Concurrent;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Music;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Music;

/// <summary>A station as listed by radio-browser.info.</summary>
public record RadioDirectoryStation(
    string Uuid,
    string Name,
    string StreamUrl,
    string? IconUrl,
    string? Tags,
    string? CountryCode,
    string? Codec,
    int? Bitrate,
    bool IsHls);

public record RadioTagDto(string Name, int Stations);

/// <summary>An open radio stream.</summary>
public record RadioStream(Stream Stream, string ContentType) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Stream.DisposeAsync();
}

/// <summary>The radio-browser.info directory (free, open, no account), and fetching streams and icons through the server.</summary>
public interface IRadioDirectory
{
    Task<IReadOnlyList<RadioDirectoryStation>> SearchAsync(string? name, string? tag, string? countryCode, int offset, int limit, CancellationToken ct);
    Task<IReadOnlyList<RadioTagDto>> TopTagsAsync(int limit, CancellationToken ct);
    Task<RadioDirectoryStation?> GetAsync(string uuid, CancellationToken ct);

    /// <summary>Tells the directory a station was played (its popularity ranking depends on it).</summary>
    Task CountClickAsync(string uuid, CancellationToken ct);

    Task<RadioStream> OpenStreamAsync(string url, CancellationToken ct);

    /// <summary>A station's logo, or null if it can't be fetched or isn't a small image.</summary>
    Task<(byte[] Bytes, string ContentType)?> GetIconAsync(string url, CancellationToken ct);
}

public record RadioStationDto(
    string Uuid,
    string Name,
    string? IconUrl,
    IReadOnlyList<string> Tags,
    string? CountryCode,
    string? Codec,
    int? Bitrate,
    bool IsFavorite);

/// <summary>
/// Internet radio in the Music app. Stations come from radio-browser.info; the family's favorites are saved in the
/// database. Streams and logos are fetched by the server (through the VPN when it's on), so stations never see
/// family devices, and http-only stations play in the https app. Radio is on or off per person, like live TV.
/// </summary>
[Service]
public class RadioService(IAppDbContext db, ICurrentUser currentUser, IRadioDirectory directory, IAuditLog audit, IChangeNotifier notifier)
{
    public const int PageSize = 40;
    public const int MaxFavorites = 200;

    // Stations looked up for playing, so a stream or logo request doesn't ask the directory every time.
    private static readonly ConcurrentDictionary<string, RadioDirectoryStation> Recent = new();

    public async Task<IReadOnlyList<RadioStationDto>> SearchAsync(string? name, string? tag, string? countryCode, int page, CancellationToken ct)
    {
        await RequireRadioAsync(ct);
        page = Math.Clamp(page, 1, 100);
        var stations = await directory.SearchAsync(Clean(name), Clean(tag), CleanCountry(countryCode), (page - 1) * PageSize, PageSize, ct);
        var favorites = await FavoriteUuidsAsync(ct);
        return stations.Where(s => !s.IsHls).Select(s => ToDto(Remember(s), favorites.Contains(s.Uuid))).ToList();
    }

    public async Task<IReadOnlyList<RadioTagDto>> TagsAsync(CancellationToken ct)
    {
        await RequireRadioAsync(ct);
        return await directory.TopTagsAsync(40, ct);
    }

    public async Task<IReadOnlyList<RadioStationDto>> FavoritesAsync(CancellationToken ct)
    {
        if (!await IsRadioAllowedAsync(ct)) return [];
        var list = await db.Set<RadioStation>().AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);
        return list.Select(s => ToDto(FromFavorite(s), true)).ToList();
    }

    public async Task<RadioStationDto> AddFavoriteAsync(string uuid, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        await RequireRadioAsync(ct);
        RequireUuid(uuid);
        var existing = await db.Set<RadioStation>().FirstOrDefaultAsync(s => s.StationUuid == uuid, ct);
        if (existing is not null) return ToDto(FromFavorite(existing), true);
        if (await db.Set<RadioStation>().CountAsync(ct) >= MaxFavorites) throw new ValidationException($"Up to {MaxFavorites} favorite stations.");

        var station = await directory.GetAsync(uuid, ct) ?? throw new NotFoundException("That station isn't listed anymore.");
        var favorite = new RadioStation
        {
            StationUuid = station.Uuid,
            Name = station.Name.Length > 200 ? station.Name[..200] : station.Name,
            StreamUrl = station.StreamUrl,
            IconUrl = station.IconUrl,
            Tags = station.Tags,
            CountryCode = station.CountryCode,
            Codec = station.Codec,
            Bitrate = station.Bitrate,
            AddedByUserId = user.Id,
        };
        db.Set<RadioStation>().Add(favorite);
        await audit.RecordAsync("music.station-added", "RadioStation", favorite.Id, $"Added radio station \"{favorite.Name}\" to favorites", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Music);
        return ToDto(FromFavorite(favorite), true);
    }

    public async Task RemoveFavoriteAsync(string uuid, CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        var favorite = await db.Set<RadioStation>().FirstOrDefaultAsync(s => s.StationUuid == uuid, ct) ?? throw new NotFoundException();
        db.Set<RadioStation>().Remove(favorite);
        await audit.RecordAsync("music.station-removed", "RadioStation", favorite.Id, $"Removed radio station \"{favorite.Name}\" from favorites", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Music);
    }

    /// <summary>Opens a station's audio for the player (counts the play in the directory, like its own apps do).</summary>
    public async Task<RadioStream> OpenStreamAsync(string uuid, CancellationToken ct)
    {
        await RequireRadioAsync(ct);
        var station = await FindAsync(uuid, ct);
        _ = directory.CountClickAsync(uuid, CancellationToken.None);
        return await directory.OpenStreamAsync(station.StreamUrl, ct);
    }

    public async Task<(byte[] Bytes, string ContentType)?> IconAsync(string uuid, CancellationToken ct)
    {
        var station = await FindAsync(uuid, ct);
        return station.IconUrl is { } url ? await directory.GetIconAsync(url, ct) : null;
    }

    /// <summary>Whether the current listener may use radio (parents set it per person; the default follows live TV's).</summary>
    public async Task<bool> IsRadioAllowedAsync(CancellationToken ct)
    {
        var user = await currentUser.GetUserAsync(ct);
        if (user is null && !currentUser.IsDisplayDevice) throw new UnauthorizedException();
        var userId = user?.Id;
        var profile = await db.Set<WatchProfile>().AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        return profile?.AllowRadio ?? (user is null || user.IsParent);
    }

    private async Task RequireRadioAsync(CancellationToken ct)
    {
        if (!await IsRadioAllowedAsync(ct)) throw new ForbiddenException("Radio is turned off for you. Ask a parent.");
    }

    private async Task<RadioDirectoryStation> FindAsync(string uuid, CancellationToken ct)
    {
        RequireUuid(uuid);
        if (Recent.TryGetValue(uuid, out var cached)) return cached;
        var favorite = await db.Set<RadioStation>().AsNoTracking().FirstOrDefaultAsync(s => s.StationUuid == uuid, ct);
        if (favorite is not null) return Remember(FromFavorite(favorite));
        var station = await directory.GetAsync(uuid, ct) ?? throw new NotFoundException("That station isn't listed anymore.");
        return Remember(station);
    }

    private async Task<HashSet<string>> FavoriteUuidsAsync(CancellationToken ct) =>
        (await db.Set<RadioStation>().AsNoTracking().Select(s => s.StationUuid).ToListAsync(ct)).ToHashSet();

    private static RadioDirectoryStation Remember(RadioDirectoryStation s)
    {
        if (Recent.Count > 5000) Recent.Clear();
        Recent[s.Uuid] = s;
        return s;
    }

    private static RadioDirectoryStation FromFavorite(RadioStation s) =>
        new(s.StationUuid, s.Name, s.StreamUrl, s.IconUrl, s.Tags, s.CountryCode, s.Codec, s.Bitrate, false);

    public static RadioStationDto ToDto(RadioDirectoryStation s, bool favorite) =>
        new(s.Uuid, s.Name.Trim(),
            string.IsNullOrWhiteSpace(s.IconUrl) ? null : $"/api/music/radio/{s.Uuid}/icon",
            (s.Tags ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5).ToList(),
            s.CountryCode, s.Codec, s.Bitrate is > 0 ? s.Bitrate : null, favorite);

    /// <summary>Station ids are UUIDs.</summary>
    public static void RequireUuid(string uuid)
    {
        if (!Guid.TryParse(uuid, out _)) throw new NotFoundException();
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(text.Trim().Length, 80)];

    private static string? CleanCountry(string? code) => code is { Length: 2 } && code.All(char.IsLetter) ? code.ToUpperInvariant() : null;
}
