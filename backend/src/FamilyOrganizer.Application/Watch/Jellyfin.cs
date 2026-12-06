using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Application.Watch;

/// <summary>Watch app settings ("Watch" section; docker-compose.yml sets them for the app container).</summary>
public class WatchOptions
{
    /// <summary>Jellyfin's address inside Docker. Empty turns the Watch app off.</summary>
    public string JellyfinUrl { get; set; } = "";

    /// <summary>The media folder as the app sees it (it writes downloaded movies here).</summary>
    public string MediaPath { get; set; } = "/media";

    /// <summary>The same folder as Jellyfin sees it.</summary>
    public string JellyfinMediaPath { get; set; } = "/media";

    /// <summary>XMLTV guide address as Jellyfin sees it (the iptv-org/epg container); empty = no guide.</summary>
    public string GuideUrl { get; set; } = "";

    /// <summary>HTTP proxy for the app's own Watch traffic (Internet Archive), e.g. the VPN container's proxy.</summary>
    public string HttpProxy { get; set; } = "";

    public bool VpnEnabled { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(JellyfinUrl);
}

/// <summary>Who a Jellyfin call is made as: a device id, plus a user access token or the app's API key.</summary>
public record JellyfinAuth(string DeviceId, string? Token);

/// <summary>Thin JSON client for Jellyfin's HTTP API.</summary>
public interface IJellyfinClient
{
    /// <summary>
    /// Sends a request and returns the parsed JSON body (null when empty). Throws
    /// <see cref="JellyfinUnavailableException"/> when Jellyfin can't be reached and
    /// <see cref="JellyfinRequestException"/> for error responses.
    /// </summary>
    Task<JsonNode?> SendAsync(HttpMethod method, string pathAndQuery, JellyfinAuth auth, object? body = null, CancellationToken ct = default);
}

public class JellyfinUnavailableException() : AppException(503, "The Watch server isn't running right now.");

public class JellyfinRequestException(int jellyfinStatus, string message) : AppException(502, message)
{
    public int JellyfinStatus { get; } = jellyfinStatus;
}

public enum WatchServerState
{
    /// <summary>Not checked yet (the app just started).</summary>
    Unknown,

    /// <summary>The Watch app is turned off (no Jellyfin address configured).</summary>
    Disabled,

    /// <summary>Jellyfin isn't reachable: the watch profile isn't running, or it's still starting.</summary>
    NotRunning,
    SettingUp,
    Ready,

    /// <summary>Jellyfin was set up by someone else, or its data no longer matches the app's.</summary>
    NeedsReset,
    Error,
}

/// <summary>The Jellyfin server's current state, kept up to date by the setup background service.</summary>
[Service(Microsoft.Extensions.DependencyInjection.ServiceLifetime.Singleton)]
public class WatchState
{
    public WatchServerState State { get; private set; } = WatchServerState.Unknown;
    public string? Message { get; private set; }
    public string? Version { get; private set; }
    public DateTime? CheckedAtUtc { get; private set; }

    public void Set(WatchServerState state, string? message = null, string? version = null)
    {
        State = state;
        Message = message;
        Version = version ?? Version;
        CheckedAtUtc = DateTime.UtcNow;
    }

    public void RequireReady()
    {
        if (State == WatchServerState.Ready) return;
        throw new AppException(503, State switch
        {
            WatchServerState.Disabled => "The Watch app isn't turned on.",
            WatchServerState.SettingUp => "The Watch server is still being set up. Try again in a minute.",
            WatchServerState.NeedsReset => Message ?? "The Watch server needs to be reset.",
            _ => "The Watch server isn't running right now.",
        });
    }
}

/// <summary>Jellyfin's parental rating scores (US ratings) offered as limits in the app.</summary>
public static class WatchRatings
{
    public record Option(int? Score, string Label);

    public static readonly IReadOnlyList<Option> Options =
    [
        new(0, "G · TV-Y · TV-G"),
        new(7, "TV-Y7"),
        new(10, "PG · TV-PG"),
        new(13, "PG-13"),
        new(14, "TV-14"),
        new(17, "R · TV-MA"),
        new(null, "No limit"),
    ];

    /// <summary>Default limit for kids and the shared Family profile.</summary>
    public const int KidDefault = 10;

    public static bool IsValid(int? score) => Options.Any(o => o.Score == score);
}

/// <summary>Lenient readers for Jellyfin's JSON: missing or differently typed values read as null.</summary>
public static class JsonNodeReaders
{
    public static string? Str(this JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    public static int? Int(this JsonNode? node) => node is JsonValue v && v.TryGetValue(out int i) ? i : null;

    public static long? Long(this JsonNode? node) => node is JsonValue v && v.TryGetValue(out long l) ? l : null;

    public static double? Double(this JsonNode? node) => node is JsonValue v && v.TryGetValue(out double d) ? d : null;

    public static bool? Bool(this JsonNode? node) => node is JsonValue v && v.TryGetValue(out bool b) ? b : null;

    public static DateTime? Utc(this JsonNode? node) =>
        DateTime.TryParse(node.Str(), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d)
            ? DateTime.SpecifyKind(d, DateTimeKind.Utc)
            : null;

    public static IEnumerable<JsonObject> Objects(this JsonNode? node) => node is JsonArray a ? a.OfType<JsonObject>() : [];
}
