using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Music;
using FamilyOrganizer.Infrastructure.Watch;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Infrastructure.Music;

/// <summary>
/// radio-browser.info (https://api.radio-browser.info): a free, community-run directory of about 50,000 internet
/// radio stations; no account or key. Streams and logos are fetched through the Watch app's outbound client, so
/// they go through the VPN when it's on.
/// </summary>
[Service(ServiceLifetime.Singleton)]
public class RadioBrowserClient(IHttpClientFactory httpClientFactory) : IRadioDirectory
{
    /// <summary>Named HttpClient for station streams and logos: like the Watch outbound client, but redirects aren't followed automatically.</summary>
    public const string HttpClientName = "radio";

    // The directory runs several mirrors; all.api... lists the ones that are up.
    private const string FallbackServer = "https://de1.api.radio-browser.info";
    private const int MaxIconBytes = 512 * 1024;

    private string? _server;
    private DateTime _serverCheckedUtc;
    private IReadOnlyList<RadioTagDto>? _tags;
    private DateTime _tagsFetchedUtc;

    public async Task<IReadOnlyList<RadioDirectoryStation>> SearchAsync(string? name, string? tag, string? countryCode, int offset, int limit, CancellationToken ct)
    {
        var query = "/json/stations/search?hidebroken=true&order=clickcount&reverse=true"
            + $"&offset={offset}&limit={limit}"
            + (name is null ? "" : $"&name={Uri.EscapeDataString(name)}")
            + (tag is null ? "" : $"&tag={Uri.EscapeDataString(tag)}&tagExact=false")
            + (countryCode is null ? "" : $"&countrycode={countryCode}");
        return ParseStations(await GetStringAsync(query, ct));
    }

    public async Task<IReadOnlyList<RadioTagDto>> TopTagsAsync(int limit, CancellationToken ct)
    {
        if (_tags is not null && DateTime.UtcNow - _tagsFetchedUtc < TimeSpan.FromDays(1)) return _tags;
        using var doc = JsonDocument.Parse(await GetStringAsync($"/json/tags?order=stationcount&reverse=true&hidebroken=true&limit={limit}", ct));
        _tags = doc.RootElement.EnumerateArray()
            .Select(t => new RadioTagDto(t.GetProperty("name").GetString() ?? "", t.TryGetProperty("stationcount", out var c) && c.TryGetInt32(out var n) ? n : 0))
            .Where(t => t.Name.Length is > 1 and < 30)
            .ToList();
        _tagsFetchedUtc = DateTime.UtcNow;
        return _tags;
    }

    public async Task<RadioDirectoryStation?> GetAsync(string uuid, CancellationToken ct) =>
        ParseStations(await GetStringAsync($"/json/stations/byuuid?uuids={Uri.EscapeDataString(uuid)}", ct)).FirstOrDefault();

    public async Task CountClickAsync(string uuid, CancellationToken ct)
    {
        try
        {
            await GetStringAsync($"/json/url/{Uri.EscapeDataString(uuid)}", ct);
        }
        catch (AppException)
        {
            // Only a popularity count; never worth failing over.
        }
    }

    public async Task<RadioStream> OpenStreamAsync(string url, CancellationToken ct)
    {
        HttpResponseMessage? response;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            // No in-stream song titles (ICY metadata): they'd be mixed into the audio the browser receives.
            response = await SendToPublicHostAsync(url, r => r.Headers.TryAddWithoutValidation("Icy-MetaData", "0"), timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new AppException(502, "The station isn't answering right now.");
        }
        if (response is null) throw new NotFoundException();
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            response.Dispose();
            throw new AppException(502, $"The station isn't playing right now ({status}).");
        }
        var type = response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg";
        // Some servers label MP3 streams oddly; browsers only need something that says audio.
        if (!type.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) && type != "application/ogg") type = "audio/mpeg";
        return new RadioStream(await response.Content.ReadAsStreamAsync(ct), type);
    }

    public async Task<(byte[] Bytes, string ContentType)?> GetIconAsync(string url, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using var response = await SendToPublicHostAsync(url, null, timeout.Token);
            var type = response?.Content.Headers.ContentType?.MediaType;
            if (response is null || !response.IsSuccessStatusCode || type is null || !type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null;
            if (response.Content.Headers.ContentLength > MaxIconBytes) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(chunk, timeout.Token)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > MaxIconBytes) return null;
            }
            // SVG can carry scripts; logos are only shown as images, but don't pass it on anyway.
            return type.Contains("svg", StringComparison.OrdinalIgnoreCase) ? null : (buffer.ToArray(), type);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            return null;
        }
    }

    public static IReadOnlyList<RadioDirectoryStation> ParseStations(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<RadioDirectoryStation>();
        foreach (var s in doc.RootElement.EnumerateArray())
        {
            var uuid = Text(s, "stationuuid");
            var url = Text(s, "url_resolved") is { Length: > 0 } resolved ? resolved : Text(s, "url");
            if (uuid is null || url is null || !IsWebUrl(url)) continue;
            list.Add(new RadioDirectoryStation(
                uuid,
                Text(s, "name") ?? "Station",
                url,
                Text(s, "favicon") is { Length: > 0 } icon && IsWebUrl(icon) ? icon : null,
                Text(s, "tags"),
                Text(s, "countrycode") is { Length: 2 } cc ? cc : null,
                Text(s, "codec") is { Length: > 0 } codec && codec != "UNKNOWN" ? codec : null,
                s.TryGetProperty("bitrate", out var b) && b.TryGetInt32(out var bitrate) ? bitrate : null,
                s.TryGetProperty("hls", out var h) && h.TryGetInt32(out var hls) && hls == 1));
        }
        return list;
    }

    private async Task<string> GetStringAsync(string pathAndQuery, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(InternetArchiveClient.HttpClientName);
        var server = await ServerAsync(client, ct);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            return await client.GetStringAsync(server + pathAndQuery, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _server = null; // try another mirror next time
            throw new AppException(503, "The radio directory isn't reachable right now.");
        }
    }

    /// <summary>Picks a directory mirror (re-checked daily, or after a failure).</summary>
    private async Task<string> ServerAsync(HttpClient client, CancellationToken ct)
    {
        if (_server is not null && DateTime.UtcNow - _serverCheckedUtc < TimeSpan.FromDays(1)) return _server;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using var doc = JsonDocument.Parse(await client.GetStringAsync("https://all.api.radio-browser.info/json/servers", timeout.Token));
            var names = doc.RootElement.EnumerateArray().Select(s => Text(s, "name")).OfType<string>().Distinct().ToList();
            _server = names.Count > 0 ? "https://" + names[Random.Shared.Next(names.Count)] : FallbackServer;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            _server = FallbackServer;
        }
        _serverCheckedUtc = DateTime.UtcNow;
        return _server;
    }

    /// <summary>
    /// GETs a station or logo address, following up to 5 redirects itself so every hop is checked to be on the public
    /// internet. Null when an address isn't allowed.
    /// </summary>
    private async Task<HttpResponseMessage?> SendToPublicHostAsync(string url, Action<HttpRequestMessage>? configure, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        for (var hop = 0; hop < 6; hop++)
        {
            if (!IsWebUrl(url) || !await IsPublicHostAsync(url, ct)) return null;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            configure?.Invoke(request);
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                url = new Uri(new Uri(url), location).ToString();
                response.Dispose();
                continue;
            }
            return response;
        }
        return null;
    }

    private static bool IsWebUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    /// <summary>
    /// Station and logo addresses come from a public directory, so the server refuses ones that point into the home
    /// or Docker network (the database, the router, ...).
    /// </summary>
    private static async Task<bool> IsPublicHostAsync(string url, CancellationToken ct)
    {
        var host = new Uri(url).Host;
        IPAddress[] addresses;
        try
        {
            addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, ct);
        }
        catch (SocketException)
        {
            return false;
        }
        return addresses.Length > 0 && addresses.All(IsPublic);
    }

    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return false;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal || address.IsIPv6Multicast);
        var b = address.GetAddressBytes();
        return !(b[0] == 10
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) // carrier-grade NAT, also Tailscale addresses
            || b[0] == 0
            || b[0] >= 224);
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()?.Trim() : null;
}
