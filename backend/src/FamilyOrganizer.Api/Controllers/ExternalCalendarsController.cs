using FamilyOrganizer.Application.Calendar;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

/// <summary>Apple iCloud (CalDAV) and ICS subscription connections. Administrators only.</summary>
[ApiController]
[Route("api/external-calendars")]
public class ExternalCalendarsController(ExternalCalendarService accounts) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ExternalAccountDto>> List(CancellationToken ct) => accounts.ListAsync(ct);

    [HttpPost]
    public Task<ExternalAccountDto> Create(CreateExternalAccountRequest request, CancellationToken ct) => accounts.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<ExternalAccountDto> Update(Guid id, UpdateExternalAccountRequest request, CancellationToken ct) => accounts.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await accounts.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/discover")]
    public Task<ExternalAccountDto> Discover(Guid id, CancellationToken ct) => accounts.DiscoverAsync(id, ct);

    [HttpPost("{id:guid}/sync")]
    public Task<ExternalAccountDto> Sync(Guid id, CancellationToken ct) => accounts.SyncNowAsync(id, ct);

    [HttpPut("{id:guid}/calendars/{calendarId:guid}")]
    public Task<ExternalAccountDto> UpdateCalendar(Guid id, Guid calendarId, UpdateExternalCalendarRequest request, CancellationToken ct) =>
        accounts.UpdateCalendarAsync(id, calendarId, request, ct);
}
