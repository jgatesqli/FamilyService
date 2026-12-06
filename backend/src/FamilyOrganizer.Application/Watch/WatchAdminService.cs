using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Watch;

public record WatchStatusDto(
    WatchServerState State,
    string? Message,
    string? Version,
    bool VpnEnabled,
    bool GuideEnabled,
    IReadOnlyList<string> ChannelPlaylists);

/// <summary>A member's (or the shared Family profile's) TV and Music limits. UserId null = Family.</summary>
public record WatchProfileDto(Guid? UserId, string Name, bool IsParent, int? MaxRatingScore, bool AllowLiveTv, bool AllowRadio);

/// <summary>AllowRadio null leaves it as it is (the TV settings page doesn't send it).</summary>
public record UpdateWatchProfileRequest(int? MaxRatingScore, bool AllowLiveTv, bool? AllowRadio = null);

public record UpdatePlaylistsRequest(IReadOnlyList<string> Playlists);

public record RatingOptionDto(int? Score, string Label);

/// <summary>Where the server's internet traffic appears to come from.</summary>
public record VpnCheckDto(bool Ok, string? Ip, string? Country, string? City, bool? IsMullvad, string? Error);

/// <summary>Checks the public address the Watch traffic leaves from (through the VPN when it's on).</summary>
public interface IWatchNetwork
{
    Task<VpnCheckDto> CheckPublicAddressAsync(CancellationToken ct);
}

/// <summary>Watch settings: server status, per-member limits (parents) and free-channel lists (admins).</summary>
[Service]
public class WatchAdminService(
    IAppDbContext db,
    ICurrentUser currentUser,
    WatchState state,
    WatchOptions options,
    WatchSetupService setup,
    WatchProfileService profiles,
    IWatchNetwork network,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    public const int MaxPlaylists = 10;

    public async Task<WatchStatusDto> StatusAsync(CancellationToken ct)
    {
        var server = await db.Set<WatchServer>().AsNoTracking().FirstOrDefaultAsync(ct);
        return new WatchStatusDto(state.State, state.Message, state.Version, options.VpnEnabled,
            !string.IsNullOrWhiteSpace(options.GuideUrl), server?.ChannelPlaylists ?? []);
    }

    public static IReadOnlyList<RatingOptionDto> Ratings() => WatchRatings.Options.Select(o => new RatingOptionDto(o.Score, o.Label)).ToList();

    /// <summary>Everyone's limits, including defaults for members who haven't watched anything yet.</summary>
    public async Task<IReadOnlyList<WatchProfileDto>> ProfilesAsync(CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var users = await db.Set<User>().AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.SortOrder).ThenBy(u => u.Name).ToListAsync(ct);
        var saved = await db.Set<WatchProfile>().AsNoTracking().ToListAsync(ct);
        var list = new List<WatchProfileDto>();
        var family = saved.FirstOrDefault(p => p.UserId is null);
        list.Add(new WatchProfileDto(null, WatchProfileService.FamilyProfileName, false,
            family is null ? WatchRatings.KidDefault : family.MaxRatingScore, family?.AllowLiveTv ?? true, family?.AllowRadio ?? true));
        foreach (var u in users)
        {
            var p = saved.FirstOrDefault(x => x.UserId == u.Id);
            list.Add(new WatchProfileDto(u.Id, u.Name, u.IsParent,
                p is null ? (u.IsParent ? null : WatchRatings.KidDefault) : p.MaxRatingScore,
                p?.AllowLiveTv ?? u.IsParent, p?.AllowRadio ?? u.IsParent));
        }
        return list;
    }

    public async Task<WatchProfileDto> UpdateProfileAsync(Guid? userId, UpdateWatchProfileRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        if (!WatchRatings.IsValid(request.MaxRatingScore)) throw new ValidationException("Pick one of the listed ratings.");
        state.RequireReady();

        User? user = null;
        if (userId is { } id)
            user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id && u.IsActive, ct) ?? throw new NotFoundException();

        var profile = await profiles.GetOrCreateAsync(user, ct);
        profile.MaxRatingScore = request.MaxRatingScore;
        profile.AllowLiveTv = request.AllowLiveTv;
        if (request.AllowRadio is { } radio) profile.AllowRadio = radio;
        await profiles.ApplyPolicyAsync(profile, ct);

        var name = user?.Name ?? WatchProfileService.FamilyProfileName;
        var limit = WatchRatings.Options.First(o => o.Score == request.MaxRatingScore).Label;
        await audit.RecordAsync("watch.limits-updated", "WatchProfile", profile.Id,
            $"TV & Music limits for {name}: {limit}, live TV {(profile.AllowLiveTv ? "on" : "off")}, radio {(profile.AllowRadio ? "on" : "off")}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Watch);
        return new WatchProfileDto(user?.Id, name, user?.IsParent ?? false, profile.MaxRatingScore, profile.AllowLiveTv, profile.AllowRadio);
    }

    /// <summary>Replaces the list of free-channel playlists (admins) and applies it to Jellyfin right away.</summary>
    public async Task<WatchStatusDto> UpdatePlaylistsAsync(UpdatePlaylistsRequest request, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        state.RequireReady();
        var urls = request.Playlists.Select(p => p.Trim()).Where(p => p != "").Distinct().ToList();
        if (urls.Count > MaxPlaylists) throw new ValidationException($"Up to {MaxPlaylists} channel lists.");
        foreach (var url in urls)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                throw new ValidationException($"\"{url}\" isn't a web address.");
        }

        var server = await db.Set<WatchServer>().FirstOrDefaultAsync(ct) ?? throw new AppException(503, "The media server isn't set up yet.");
        server.ChannelPlaylists = urls;
        await audit.RecordAsync("watch.channels-updated", "WatchServer", server.Id, $"Changed the free channel lists ({urls.Count})", ct);
        await db.SaveChangesAsync(ct);
        await setup.EnsureAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Watch);
        return await StatusAsync(ct);
    }

    public async Task RefreshGuideAsync(CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        state.RequireReady();
        await setup.RefreshGuideAsync(ct);
    }

    public async Task RescanAsync(CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        state.RequireReady();
        await setup.RescanLibrariesAsync(ct);
    }

    public async Task<VpnCheckDto> CheckVpnAsync(CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        return await network.CheckPublicAddressAsync(ct);
    }
}
