using FamilyOrganizer.Application.Calendar;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/calendar")]
public class CalendarController(CalendarService calendar) : ControllerBase
{
    /// <summary>Occurrences between two dates (inclusive), with recurring events expanded.</summary>
    [HttpGet("events")]
    public Task<IReadOnlyList<CalendarOccurrenceDto>> Events([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        calendar.ListOccurrencesAsync(from, to, ct);

    [HttpGet("events/{id:guid}")]
    public Task<CalendarEventDto> Get(Guid id, CancellationToken ct) => calendar.GetAsync(id, ct);

    [HttpPost("events")]
    public Task<CalendarEventDto> Create(SaveEventRequest request, CancellationToken ct) => calendar.CreateAsync(request, ct);

    [HttpPut("events/{id:guid}")]
    public Task<CalendarEventDto> Update(
        Guid id,
        SaveEventRequest request,
        [FromQuery] EditScope scope = EditScope.Series,
        [FromQuery] DateTime? occurrenceStart = null,
        CancellationToken ct = default) =>
        calendar.UpdateAsync(id, scope, occurrenceStart, request, ct);

    [HttpDelete("events/{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] EditScope scope = EditScope.Series,
        [FromQuery] DateTime? occurrenceStart = null,
        CancellationToken ct = default)
    {
        await calendar.DeleteAsync(id, scope, occurrenceStart, ct);
        return NoContent();
    }
}
