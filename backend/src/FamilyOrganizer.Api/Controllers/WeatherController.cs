using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Weather;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/weather")]
public class WeatherController(WeatherService weather, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>The stored forecast (refreshed in the background every 30 minutes).</summary>
    [HttpGet]
    public Task<WeatherDto> Get(CancellationToken ct) => weather.GetAsync(ct);

    /// <summary>Fetches a new forecast now.</summary>
    [HttpPost("refresh")]
    public async Task<WeatherDto> Refresh(CancellationToken ct)
    {
        await currentUser.RequireUserAsync(ct);
        await weather.RefreshAsync(ct);
        return await weather.GetAsync(ct);
    }
}
