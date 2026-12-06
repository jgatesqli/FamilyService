using FamilyOrganizer.Application.Watch;
using FamilyOrganizer.Infrastructure.Watch;

namespace FamilyOrganizer.Api.Infrastructure;

/// <summary>
/// Streams video, HLS playlists/segments, subtitles and images from Jellyfin to the browser. Jellyfin itself is never
/// exposed: only the paths in <see cref="WatchUrls"/> pass, and the viewer's Jellyfin token is added here, so it
/// never reaches the browser. Range requests pass through, so seeking works.
/// </summary>
public static class WatchMediaProxy
{
    private static readonly string[] RequestHeaders = ["Range", "If-Range", "If-None-Match", "If-Modified-Since", "Accept"];
    private static readonly HashSet<string> SkippedResponseHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Transfer-Encoding", "Connection", "Keep-Alive", "Set-Cookie", "Server", "Access-Control-Allow-Origin",
    };

    public static void MapWatchMedia(this IEndpointRouteBuilder app) =>
        app.MapMethods(WatchUrls.ProxyPrefix + "/{**path}", ["GET", "HEAD"], HandleAsync);

    private static async Task HandleAsync(HttpContext context, string path, WatchOptions options, IHttpClientFactory clients,
        WatchProfileService profiles)
    {
        var ct = context.RequestAborted;
        if (!options.Enabled || !WatchUrls.IsAllowed(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var url = options.JellyfinUrl.TrimEnd('/') + "/" + path + WatchUrls.StripTokens(context.Request.QueryString.Value ?? "");
        using var request = new HttpRequestMessage(HttpMethods.IsHead(context.Request.Method) ? HttpMethod.Head : HttpMethod.Get, url);
        foreach (var name in RequestHeaders)
        {
            if (context.Request.Headers.TryGetValue(name, out var value)) request.Headers.TryAddWithoutValidation(name, value.ToArray());
        }

        // Images are public in Jellyfin; everything else plays as the viewer.
        var auth = WatchUrls.IsImage(path) ? WatchSetupService.ServerDevice : (await profiles.GetCurrentAsync(ct)).Auth;
        request.Headers.TryAddWithoutValidation("Authorization", JellyfinClient.AuthorizationHeader(auth));

        HttpResponseMessage response;
        try
        {
            response = await clients.CreateClient(JellyfinClient.HttpClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (HttpRequestException)
        {
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            return;
        }

        using (response)
        {
            context.Response.StatusCode = (int)response.StatusCode;
            foreach (var header in response.Headers.Concat(response.Content.Headers))
            {
                if (!SkippedResponseHeaders.Contains(header.Key)) context.Response.Headers[header.Key] = header.Value.ToArray();
            }
            if (HttpMethods.IsHead(context.Request.Method)) return;
            await using var body = await response.Content.ReadAsStreamAsync(ct);
            await body.CopyToAsync(context.Response.Body, ct);
        }
    }
}
