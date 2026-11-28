using FamilyOrganizer.Api.Auth;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Households;
using FamilyOrganizer.Infrastructure.Weather;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/setup")]
[AllowAnonymous]
public class SetupController(SetupService setup, GeocodingService geocoding) : ControllerBase
{
    [HttpGet("status")]
    public async Task<object> Status(CancellationToken ct) => new { setupRequired = await setup.IsSetupRequiredAsync(ct) };

    [EnableRateLimiting("login")]
    [HttpPost]
    public async Task<IActionResult> Complete(SetupRequest request, CancellationToken ct)
    {
        var admin = await setup.CompleteSetupAsync(request, ct);
        await HttpContext.SignInUserAsync(admin, AppClaims.MethodPassword, onDisplayDevice: false);
        return NoContent();
    }

    /// <summary>Location search for the wizard (only while setup is still required).</summary>
    [HttpGet("geocode")]
    public async Task<IReadOnlyList<GeocodeResult>> Geocode([FromQuery] string q, CancellationToken ct)
    {
        if (!await setup.IsSetupRequiredAsync(ct)) throw new ForbiddenException();
        return await geocoding.SearchAsync(q, ct);
    }
}
