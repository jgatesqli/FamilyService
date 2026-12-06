using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Watch;

/// <summary>The Jellyfin user a request plays as, with a valid access token.</summary>
public record WatchSession(WatchProfile Profile, JellyfinAuth Auth)
{
    public string UserId => Profile.JellyfinUserId;
}

/// <summary>
/// Maps family members to hidden Jellyfin users, created on first use. A logged-in member watches as themselves;
/// a family display with nobody logged in watches as the shared Family profile.
/// </summary>
[Service]
public class WatchProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IJellyfinClient jellyfin,
    ISecretProtector secrets,
    WatchSetupService setup,
    WatchState state)
{
    public const string FamilyProfileName = "Family";

    /// <summary>The current viewer's session, creating their Jellyfin user if needed.</summary>
    public async Task<WatchSession> GetCurrentAsync(CancellationToken ct)
    {
        state.RequireReady();
        var user = await currentUser.GetUserAsync(ct);
        if (user is null && !currentUser.IsDisplayDevice) throw new UnauthorizedException();
        var profile = await GetOrCreateAsync(user, ct);
        return await SessionAsync(profile, ct);
    }

    /// <summary>Calls Jellyfin as the viewer, logging in again once if the stored token stopped working.</summary>
    public async Task<JsonNode?> CallAsync(WatchSession session, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            return await jellyfin.SendAsync(method, path, session.Auth, body, ct);
        }
        catch (JellyfinRequestException ex) when (ex.JellyfinStatus == 401)
        {
            var fresh = await LoginAsync(session.Profile, ct);
            return await jellyfin.SendAsync(method, path, fresh.Auth, body, ct);
        }
    }

    /// <summary>A member's profile (null = the shared Family profile), creating it if needed.</summary>
    public async Task<WatchProfile> GetOrCreateAsync(User? user, CancellationToken ct)
    {
        var userId = user?.Id;
        var profile = await db.Set<WatchProfile>().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is not null) return profile;

        state.RequireReady();
        var server = await setup.GetServerAuthAsync(ct);
        var password = WatchSetupService.NewSecret();
        var baseName = user?.Name.Trim() is { Length: > 0 } n ? n : FamilyProfileName;

        // Jellyfin user names are unique; a member called "Family" (or a re-added member) gets a number.
        JsonNode? created = null;
        string name = baseName;
        for (var i = 1; created is null; i++)
        {
            name = i == 1 ? baseName : $"{baseName} {i}";
            try
            {
                created = await jellyfin.SendAsync(HttpMethod.Post, "/Users/New", server, new { Name = name, Password = password }, ct);
            }
            catch (JellyfinRequestException ex) when (ex.JellyfinStatus == 400 && i < 20)
            {
            }
        }

        // Kids and the shared kitchen profile start limited; parents adjust this in Watch settings.
        var isKidOrFamily = user is null || !user.IsParent;
        profile = new WatchProfile
        {
            UserId = userId,
            JellyfinUserId = created!["Id"].Str() ?? throw new AppException(502, "Jellyfin didn't return the new user."),
            JellyfinUserName = name,
            PasswordProtected = secrets.Protect(password),
            MaxRatingScore = isKidOrFamily ? WatchRatings.KidDefault : null,
            AllowLiveTv = user is null || user.IsParent,
            AllowRadio = user is null || user.IsParent,
        };
        await ApplyPolicyAsync(profile, ct);
        db.Set<WatchProfile>().Add(profile);
        await db.SaveChangesAsync(ct);
        return profile;
    }

    /// <summary>Pushes the profile's limits to its Jellyfin user.</summary>
    public async Task ApplyPolicyAsync(WatchProfile profile, CancellationToken ct)
    {
        var server = await setup.GetServerAuthAsync(ct);
        var user = await jellyfin.SendAsync(HttpMethod.Get, $"/Users/{profile.JellyfinUserId}", server, ct: ct);
        // Jellyfin requires the whole policy object, so change the current one.
        if (user?["Policy"] is not JsonObject policy) throw new AppException(502, "Jellyfin didn't return the user's settings.");
        policy["IsAdministrator"] = false;
        policy["MaxParentalRating"] = profile.MaxRatingScore;
        policy["MaxParentalSubRating"] = null;
        policy["EnableLiveTvAccess"] = profile.AllowLiveTv;
        policy["EnableLiveTvManagement"] = false;
        // Live TV always streams through the server, so channel providers never see family devices.
        policy["ForceRemoteSourceTranscoding"] = true;
        policy["EnableRemoteAccess"] = true;
        policy["EnableContentDeletion"] = false;
        policy["EnableAllFolders"] = true;
        policy["EnableMediaPlayback"] = true;
        await jellyfin.SendAsync(HttpMethod.Post, $"/Users/{profile.JellyfinUserId}/Policy", server, policy, ct);
    }

    private async Task<WatchSession> SessionAsync(WatchProfile profile, CancellationToken ct) =>
        profile.AccessTokenProtected is { } token
            ? new WatchSession(profile, new JellyfinAuth(DeviceId(profile), secrets.Unprotect(token)))
            : await LoginAsync(profile, ct);

    private async Task<WatchSession> LoginAsync(WatchProfile profile, CancellationToken ct)
    {
        var device = new JellyfinAuth(DeviceId(profile), null);
        var result = await jellyfin.SendAsync(HttpMethod.Post, "/Users/AuthenticateByName", device,
            new { Username = profile.JellyfinUserName, Pw = secrets.Unprotect(profile.PasswordProtected) }, ct);
        var token = result?["AccessToken"].Str() ?? throw new AppException(502, "Jellyfin didn't accept the profile's login.");
        profile.AccessTokenProtected = secrets.Protect(token);
        await db.SaveChangesAsync(ct);
        return new WatchSession(profile, device with { Token = token });
    }

    /// <summary>One Jellyfin "device" per profile, so logging in again replaces the old session instead of piling up.</summary>
    private static string DeviceId(WatchProfile profile) => $"familyhub-{profile.Id:N}";
}
