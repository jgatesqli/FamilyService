using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Households;
using FamilyOrganizer.Infrastructure.Weather;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/household")]
public class HouseholdController(HouseholdService household, GeocodingService geocoding, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public HouseholdDto Get() => household.Get() ?? throw new NotFoundException("Household is not set up.");

    [HttpPut]
    public Task<HouseholdDto> Update(HouseholdDto request, CancellationToken ct) => household.UpdateAsync(request, ct);

    [HttpGet("geocode")]
    public async Task<IReadOnlyList<GeocodeResult>> Geocode([FromQuery] string q, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        return await geocoding.SearchAsync(q, ct);
    }
}
