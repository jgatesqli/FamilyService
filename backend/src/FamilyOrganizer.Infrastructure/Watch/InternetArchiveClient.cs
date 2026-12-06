using System.Globalization;
using System.Text.Json;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Watch;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Infrastructure.Watch;

/// <summary>
/// The Internet Archive's public APIs (no account or key): advancedsearch for browsing, /metadata for an item's
/// files, /download for the files themselves. Traffic goes through the VPN proxy when it's configured.
/// </summary>
[Service(ServiceLifetime.Singleton)]
public class InternetArchiveClient(IHttpClientFactory httpClientFactory) : IInternetArchive
{
    /// <summary>Named HttpClient for the Watch app's own internet traffic (uses the VPN proxy when set).</summary>
    public const string HttpClientName = "watch-outbound";

    public async Task<ArchiveSearchResult> SearchAsync(string baseQuery, string? search, int page, int rows, CancellationToken ct)
    {
        var json = await GetStringAsync(BuildSearchUrl(baseQuery, search, page, rows), ct);
        return ParseSearch(json);
    }

    public async Task<ArchiveItem?> GetItemAsync(string identifier, CancellationToken ct)
    {
        var json = await GetStringAsync($"https://archive.org/metadata/{Uri.EscapeDataString(identifier)}", ct);
        return ParseItem(json);
    }

    public async Task<(Stream Stream, string ContentType)?> OpenThumbnailAsync(string identifier, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var response = await client.GetAsync($"https://archive.org/services/img/{Uri.EscapeDataString(identifier)}", HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            return null;
        }
        return (await response.Content.ReadAsStreamAsync(ct), response.Content.Headers.ContentType?.ToString() ?? "image/jpeg");
    }

    public async Task<ArchiveFileStream> OpenFileAsync(string identifier, string fileName, string? range, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var url = $"https://archive.org/download/{Uri.EscapeDataString(identifier)}/{Uri.EscapeDataString(fileName)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(range)) request.Headers.TryAddWithoutValidation("Range", range);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AppException(503, $"The Internet Archive isn't reachable: {ex.Message}");
        }
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            response.Dispose();
            throw new AppException(502, $"The Internet Archive answered {status}.");
        }
        var headers = response.Content.Headers;
        return new ArchiveFileStream(await response.Content.ReadAsStreamAsync(ct), (int)response.StatusCode,
            headers.ContentType?.ToString() ?? "application/octet-stream", headers.ContentLength, headers.ContentRange?.ToString());
    }

    public static string BuildSearchUrl(string baseQuery, string? search, int page, int rows)
    {
        var q = baseQuery;
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Keep only words; the search syntax has operators we don't want people to trip over.
            var words = string.Join(' ', search.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(w => new string(w.Where(char.IsLetterOrDigit).ToArray()))
                .Where(w => w.Length > 0)
                .Take(8));
            if (words.Length > 0) q += $" AND ({words})";
        }
        var sort = string.IsNullOrWhiteSpace(search) ? "&sort[]=downloads+desc" : "";
        return "https://archive.org/advancedsearch.php?q=" + Uri.EscapeDataString(q)
            + "&fl[]=identifier&fl[]=title&fl[]=creator&fl[]=year&fl[]=description&fl[]=downloads"
            + sort + $"&rows={rows}&page={page}&output=json";
    }

    public static ArchiveSearchResult ParseSearch(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var response = doc.RootElement.GetProperty("response");
        var docs = new List<ArchiveDoc>();
        foreach (var d in response.GetProperty("docs").EnumerateArray())
        {
            var id = Text(d, "identifier");
            if (id is null || !FreeMovieRules.IsValidIdentifier(id)) continue;
            docs.Add(new ArchiveDoc(id, Text(d, "title") ?? id, Text(d, "creator"), Year(Text(d, "year")), Text(d, "description"), Number(d, "downloads") ?? 0));
        }
        return new ArchiveSearchResult(response.TryGetProperty("numFound", out var n) && n.TryGetInt32(out var total) ? total : docs.Count, docs);
    }

    public static ArchiveItem? ParseItem(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("metadata", out var meta)) return null;
        var isDark = root.TryGetProperty("is_dark", out var dark) && dark.ValueKind == JsonValueKind.True;
        var files = new List<ArchiveFile>();
        if (root.TryGetProperty("files", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in list.EnumerateArray())
            {
                var name = Text(f, "name");
                if (name is null) continue;
                files.Add(new ArchiveFile(name, Text(f, "format") ?? "", Number(f, "size"), Seconds(Text(f, "length")), (int?)Number(f, "height"),
                    Text(f, "title"), Text(f, "track"), Text(f, "creator"), Text(f, "album")));
            }
        }
        var collections = meta.TryGetProperty("collection", out var c)
            ? c.ValueKind == JsonValueKind.Array
                ? c.EnumerateArray().Select(x => x.GetString()).OfType<string>().ToList()
                : c.ValueKind == JsonValueKind.String ? [c.GetString()!] : []
            : new List<string>();
        var identifier = Text(meta, "identifier") ?? "";
        return new ArchiveItem(identifier, Text(meta, "title") ?? identifier, Text(meta, "creator"), Year(Text(meta, "year") ?? Text(meta, "date")),
            Text(meta, "description"), Text(meta, "licenseurl"), isDark, collections, files);
    }

    /// <summary>File lengths are seconds ("240.9") or minutes:seconds ("06:21").</summary>
    public static double? Seconds(string? length)
    {
        if (string.IsNullOrWhiteSpace(length)) return null;
        if (double.TryParse(length, NumberStyles.Float, CultureInfo.InvariantCulture, out var secs)) return secs;
        var parts = length.Split(':');
        double total = 0;
        foreach (var p in parts)
        {
            if (!double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return null;
            total = total * 60 + n;
        }
        return total;
    }

    private async Task<string> GetStringAsync(string url, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            return await client.GetStringAsync(url, timeout.Token);
        }
        catch (HttpRequestException ex)
        {
            throw new AppException(503, $"The Internet Archive isn't reachable: {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AppException(503, "The Internet Archive took too long to answer.");
        }
    }

    /// <summary>Archive metadata values may be a string, a number or an array of strings.</summary>
    private static string? Text(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.Array => v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText()).FirstOrDefault(),
            _ => null,
        };
    }

    private static long? Number(JsonElement e, string name) =>
        long.TryParse(Text(e, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n
        : double.TryParse(Text(e, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (long)d : null;

    /// <summary>"1926", "1926-05-01" -> 1926.</summary>
    private static int? Year(string? text) =>
        text is { Length: >= 4 } && int.TryParse(text[..4], NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y is > 1850 and < 2100 ? y : null;
}

/// <summary>Asks Mullvad's checker which address the Watch traffic leaves from (it works for any VPN, or none).</summary>
[Service(ServiceLifetime.Singleton)]
public class WatchNetwork(IHttpClientFactory httpClientFactory) : IWatchNetwork
{
    public async Task<VpnCheckDto> CheckPublicAddressAsync(CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient(InternetArchiveClient.HttpClientName);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var doc = JsonDocument.Parse(await client.GetStringAsync("https://am.i.mullvad.net/json", timeout.Token));
            var r = doc.RootElement;
            string? S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            bool? mullvad = r.TryGetProperty("mullvad_exit_ip", out var m) && m.ValueKind is JsonValueKind.True or JsonValueKind.False ? m.GetBoolean() : null;
            return new VpnCheckDto(true, S("ip"), S("country"), S("city"), mullvad, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new VpnCheckDto(false, null, null, null, null, ex is TaskCanceledException ? "Timed out." : ex.Message);
        }
    }
}
