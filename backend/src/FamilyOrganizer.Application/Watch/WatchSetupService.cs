using System.Security.Cryptography;
using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Watch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyOrganizer.Application.Watch;

/// <summary>
/// Sets up and maintains the Jellyfin server so nobody ever has to open its own screens: completes its first-run
/// wizard with a random admin password, creates an API key, and keeps the libraries, free-channel tuners and TV guide
/// in line with the app's settings. Runs from a background service every few minutes, and on demand after changes.
/// </summary>
[Service]
public class WatchSetupService(
    IAppDbContext db,
    IJellyfinClient jellyfin,
    ISecretProtector secrets,
    WatchOptions options,
    WatchState state,
    ILogger<WatchSetupService> logger)
{
    public const string AdminUserName = "familyhub-admin";
    public const string ApiKeyAppName = "Family Hub";
    public static readonly JellyfinAuth ServerDevice = new("familyhub-server", null);

    /// <summary>Free channels the app starts with; admins can change the list in Watch settings.</summary>
    public static readonly string[] DefaultPlaylists = ["https://iptv-org.github.io/iptv/countries/us.m3u"];

    /// <summary>Libraries the app creates, as (name, Jellyfin collection type, folder under the media path).</summary>
    public static readonly (string Name, string Type, string Folder)[] Libraries =
    [
        ("Movies", "movies", "Movies"),
        ("Shows", "tvshows", "Shows"),
        ("Music", "music", "Music"),
    ];

    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Checks Jellyfin and brings it in line with the app. Updates <see cref="WatchState"/>; never throws for Jellyfin problems.</summary>
    public async Task EnsureAsync(CancellationToken ct)
    {
        if (!options.Enabled)
        {
            state.Set(WatchServerState.Disabled);
            return;
        }

        await Gate.WaitAsync(ct);
        try
        {
            await EnsureCoreAsync(ct);
        }
        catch (JellyfinUnavailableException)
        {
            state.Set(WatchServerState.NotRunning);
        }
        catch (AppException ex)
        {
            logger.LogWarning("Watch server setup failed: {Message}", ex.Message);
            state.Set(WatchServerState.Error, ex.Message);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>The app's API key, for admin-level calls. Requires a finished setup.</summary>
    public async Task<JellyfinAuth> GetServerAuthAsync(CancellationToken ct)
    {
        var server = await db.Set<WatchServer>().AsNoTracking().FirstOrDefaultAsync(ct)
            ?? throw new AppException(503, "The media server isn't set up yet.");
        return ServerDevice with { Token = secrets.Unprotect(server.ApiKeyProtected) };
    }

    /// <summary>Asks Jellyfin to look for new and removed files in all libraries.</summary>
    public async Task RescanLibrariesAsync(CancellationToken ct) =>
        await jellyfin.SendAsync(HttpMethod.Post, "/Library/Refresh", await GetServerAuthAsync(ct), ct: ct);

    /// <summary>Reloads the channel lists and the TV guide.</summary>
    public async Task RefreshGuideAsync(CancellationToken ct) => await RunTaskAsync("RefreshGuide", await GetServerAuthAsync(ct), ct);

    private async Task EnsureCoreAsync(CancellationToken ct)
    {
        var info = await jellyfin.SendAsync(HttpMethod.Get, "/System/Info/Public", ServerDevice, ct: ct);
        var version = info?["Version"].Str();
        var wizardDone = info?["StartupWizardCompleted"].Bool() ?? false;
        var server = await db.Set<WatchServer>().FirstOrDefaultAsync(ct);

        if (!wizardDone)
        {
            state.Set(WatchServerState.SettingUp, version: version);
            server = await RunFirstTimeSetupAsync(server, ct);
        }
        else if (server is null)
        {
            state.Set(WatchServerState.NeedsReset,
                "Jellyfin was already set up outside the app. Remove its data (docker volume family-organizer_jellyfin-config) so the app can set it up.",
                version);
            return;
        }

        var auth = ServerDevice with { Token = secrets.Unprotect(server.ApiKeyProtected) };
        try
        {
            await jellyfin.SendAsync(HttpMethod.Get, "/System/Info", auth, ct: ct);
        }
        catch (JellyfinRequestException ex) when (ex.JellyfinStatus is 401 or 403)
        {
            state.Set(WatchServerState.NeedsReset,
                "Jellyfin no longer accepts the app's key. Remove its data (docker volume family-organizer_jellyfin-config) so the app can set it up again.",
                version);
            return;
        }

        await EnsureLibrariesAsync(auth, ct);
        await EnsureLiveTvAsync(server, auth, ct);
        state.Set(WatchServerState.Ready, version: version);
    }

    private async Task<WatchServer> RunFirstTimeSetupAsync(WatchServer? stale, CancellationToken ct)
    {
        logger.LogInformation("Setting up the Watch server (Jellyfin) for the first time");

        // A fresh Jellyfin (its data was removed): forget the old one's users and key.
        if (stale is not null) db.Set<WatchServer>().Remove(stale);
        db.Set<WatchProfile>().RemoveRange(await db.Set<WatchProfile>().ToListAsync(ct));

        var password = NewSecret();
        var anon = ServerDevice;
        await jellyfin.SendAsync(HttpMethod.Post, "/Startup/Configuration", anon,
            new { UICulture = "en-US", MetadataCountryCode = "US", PreferredMetadataLanguage = "en" }, ct);
        await jellyfin.SendAsync(HttpMethod.Get, "/Startup/User", anon, ct: ct); // creates the first user
        await jellyfin.SendAsync(HttpMethod.Post, "/Startup/User", anon, new { Name = AdminUserName, Password = password }, ct);
        // "Remote" means anything that isn't the Jellyfin container itself, which includes this app.
        await jellyfin.SendAsync(HttpMethod.Post, "/Startup/RemoteAccess", anon, new { EnableRemoteAccess = true }, ct);
        await jellyfin.SendAsync(HttpMethod.Post, "/Startup/Complete", anon, ct: ct);

        var login = await jellyfin.SendAsync(HttpMethod.Post, "/Users/AuthenticateByName", anon, new { Username = AdminUserName, Pw = password }, ct);
        var adminAuth = anon with { Token = login?["AccessToken"].Str() };
        await jellyfin.SendAsync(HttpMethod.Post, $"/Auth/Keys?app={Uri.EscapeDataString(ApiKeyAppName)}", adminAuth, ct: ct);
        var keys = await jellyfin.SendAsync(HttpMethod.Get, "/Auth/Keys", adminAuth, ct: ct);
        var apiKey = keys?["Items"].Objects()
            .LastOrDefault(k => k["AppName"].Str() == ApiKeyAppName)?["AccessToken"].Str()
            ?? throw new AppException(502, "Jellyfin didn't return an API key.");

        var server = new WatchServer
        {
            AdminUserName = AdminUserName,
            AdminPasswordProtected = secrets.Protect(password),
            ApiKeyProtected = secrets.Protect(apiKey),
            ChannelPlaylists = [.. DefaultPlaylists],
        };
        db.Set<WatchServer>().Add(server);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Watch server set up");
        return server;
    }

    private async Task EnsureLibrariesAsync(JellyfinAuth auth, CancellationToken ct)
    {
        var existing = (await jellyfin.SendAsync(HttpMethod.Get, "/Library/VirtualFolders", auth, ct: ct)).Objects()
            .Select(f => f["Name"].Str())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, type, folder) in Libraries)
        {
            if (existing.Contains(name)) continue;
            try
            {
                Directory.CreateDirectory(Path.Combine(options.MediaPath, folder));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Can't create media folder {Folder}: {Message}", folder, ex.Message);
                continue;
            }

            var path = $"{options.JellyfinMediaPath.TrimEnd('/')}/{folder}";
            await jellyfin.SendAsync(HttpMethod.Post,
                $"/Library/VirtualFolders?name={Uri.EscapeDataString(name)}&collectionType={type}&paths={Uri.EscapeDataString(path)}&refreshLibrary=true",
                auth, new { LibraryOptions = new { } }, ct);
            logger.LogInformation("Added Watch library {Name} ({Path})", name, path);
        }
    }

    private async Task EnsureLiveTvAsync(WatchServer server, JellyfinAuth auth, CancellationToken ct)
    {
        var config = await jellyfin.SendAsync(HttpMethod.Get, "/System/Configuration/livetv", auth, ct: ct);
        var changed = false;

        var tuners = config?["TunerHosts"].Objects().ToList() ?? [];
        var wanted = server.ChannelPlaylists.ToHashSet(StringComparer.Ordinal);
        foreach (var tuner in tuners)
        {
            var url = tuner["Url"].Str();
            if (url is not null && wanted.Contains(url)) continue;
            var id = tuner["Id"].Str();
            await jellyfin.SendAsync(HttpMethod.Delete, $"/LiveTv/TunerHosts?id={Uri.EscapeDataString(id ?? "")}", auth, ct: ct);
            changed = true;
        }

        var present = tuners.Select(t => t["Url"].Str()).ToHashSet(StringComparer.Ordinal);
        foreach (var url in server.ChannelPlaylists.Where(u => !present.Contains(u)))
        {
            await jellyfin.SendAsync(HttpMethod.Post, "/LiveTv/TunerHosts", auth, new
            {
                Type = "m3u",
                Url = url,
                FriendlyName = PlaylistName(url),
                AllowStreamSharing = true,
                AllowHWTranscoding = true,
                IgnoreDts = true,
                TunerCount = 0,
            }, ct);
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(options.GuideUrl))
        {
            if (!(config?["ListingProviders"]).Objects().Any(p => p["Path"].Str() == options.GuideUrl))
            {
                await jellyfin.SendAsync(HttpMethod.Post, "/LiveTv/ListingProviders?validateListings=false&validateLogin=false", auth,
                    new { Type = "xmltv", Path = options.GuideUrl, EnableAllTuners = true }, ct);
                changed = true;
            }
        }

        // Channels are imported (and matched to the guide) by Jellyfin's "Refresh Guide" task.
        if (changed) await RunTaskAsync("RefreshGuide", auth, ct);
    }

    private async Task RunTaskAsync(string key, JellyfinAuth auth, CancellationToken ct)
    {
        var tasks = await jellyfin.SendAsync(HttpMethod.Get, "/ScheduledTasks", auth, ct: ct);
        var id = tasks.Objects().FirstOrDefault(t => t["Key"].Str() == key)?["Id"].Str();
        if (id is not null) await jellyfin.SendAsync(HttpMethod.Post, $"/ScheduledTasks/Running/{id}", auth, ct: ct);
    }

    /// <summary>"https://iptv-org.github.io/iptv/countries/us.m3u" -> "us".</summary>
    public static string PlaylistName(string url)
    {
        var name = Path.GetFileNameWithoutExtension(new Uri(url).AbsolutePath);
        return string.IsNullOrEmpty(name) ? "Channels" : name;
    }

    public static string NewSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_');
}
