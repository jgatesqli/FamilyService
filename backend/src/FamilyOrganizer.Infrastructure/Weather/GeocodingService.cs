using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Infrastructure.Weather;

public record GeocodeResult(string Name, string? Region, string? Country, double Latitude, double Longitude, string? TimeZone)
{
    public string DisplayName => string.Join(", ", new[] { Name, Region, Country }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

/// <summary>City search for the household location, using the free Open-Meteo geocoding API.</summary>
[Service]
public class GeocodingService(IHttpClientFactory httpClientFactory)
{
    public async Task<IReadOnlyList<GeocodeResult>> SearchAsync(string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2) return [];

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        var url = $"https://geocoding-api.open-meteo.com/v1/search?count=8&language=en&format=json&name={Uri.EscapeDataString(query.Trim())}";
        try
        {
            var response = await client.GetFromJsonAsync<OpenMeteoGeocodeResponse>(url, ct);
            return response?.Results?
                .Select(r => new GeocodeResult(r.Name, r.Admin1, r.Country, r.Latitude, r.Longitude, r.Timezone))
                .ToList() ?? [];
        }
        catch (HttpRequestException)
        {
            throw new AppException(503, "Location search is unavailable (no internet connection?). You can enter latitude and longitude instead.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AppException(503, "Location search timed out. You can enter latitude and longitude instead.");
        }
    }

    private sealed record OpenMeteoGeocodeResponse([property: JsonPropertyName("results")] List<OpenMeteoPlace>? Results);

    private sealed record OpenMeteoPlace(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("admin1")] string? Admin1,
        [property: JsonPropertyName("country")] string? Country,
        [property: JsonPropertyName("latitude")] double Latitude,
        [property: JsonPropertyName("longitude")] double Longitude,
        [property: JsonPropertyName("timezone")] string? Timezone);
}
