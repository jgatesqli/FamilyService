using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Watch;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Infrastructure.Watch;

/// <summary>JSON calls to Jellyfin's HTTP API (https://api.jellyfin.org).</summary>
[Service(ServiceLifetime.Singleton)]
public class JellyfinClient(IHttpClientFactory httpClientFactory, WatchOptions options) : IJellyfinClient
{
    /// <summary>Named HttpClient for Jellyfin; also used (without a timeout) by the media proxy.</summary>
    public const string HttpClientName = "jellyfin";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = null };

    public async Task<JsonNode?> SendAsync(HttpMethod method, string pathAndQuery, JellyfinAuth auth, object? body = null, CancellationToken ct = default)
    {
        if (!options.Enabled) throw new JellyfinUnavailableException();
        using var request = new HttpRequestMessage(method, options.JellyfinUrl.TrimEnd('/') + pathAndQuery);
        request.Headers.TryAddWithoutValidation("Authorization", AuthorizationHeader(auth));
        if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);

        var client = httpClientFactory.CreateClient(HttpClientName);
        HttpResponseMessage response;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            response = await client.SendAsync(request, timeout.Token);
        }
        catch (HttpRequestException)
        {
            throw new JellyfinUnavailableException();
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new JellyfinUnavailableException();
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            // Jellyfin answers 503 while it's still starting up.
            if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable) throw new JellyfinUnavailableException();
            if (!response.IsSuccessStatusCode)
            {
                var detail = text.Length > 200 ? text[..200] : text;
                throw new JellyfinRequestException((int)response.StatusCode,
                    $"The media server refused {method} {pathAndQuery.Split('?')[0]} ({(int)response.StatusCode}){(detail.Length > 0 ? ": " + detail : "")}");
            }
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                return JsonNode.Parse(text);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public static string AuthorizationHeader(JellyfinAuth auth)
    {
        var header = $"MediaBrowser Client=\"Family Hub\", Device=\"Family Hub\", DeviceId=\"{auth.DeviceId}\", Version=\"1.0\"";
        return auth.Token is null ? header : header + $", Token=\"{auth.Token}\"";
    }
}
