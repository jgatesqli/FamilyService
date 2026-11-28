using FamilyOrganizer.Application.Chores;
using FamilyOrganizer.Domain.Chores;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/chores")]
public class ChoresController(ChoreService chores) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ChoreDto>> List(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? assigneeId,
        [FromQuery] ChoreStatus? status,
        [FromQuery] string? view,
        [FromQuery] bool includeOverdue = false,
        CancellationToken ct = default) =>
        chores.ListAsync(new ChoreQuery(from, to, assigneeId, status, view, includeOverdue), ct);

    [HttpGet("{id:guid}")]
    public Task<ChoreDetailDto> Get(Guid id, CancellationToken ct) => chores.GetAsync(id, ct);

    [HttpPost]
    public Task<CreateChoreResult> Create(ChoreRequest request, CancellationToken ct) => chores.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<ChoreDto> Update(Guid id, ChoreRequest request, CancellationToken ct) => chores.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await chores.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/complete")]
    public Task<ChoreDto> Complete(Guid id, CancellationToken ct) => chores.CompleteAsync(id, ct);

    [HttpPost("{id:guid}/verify")]
    public Task<ChoreDto> Verify(Guid id, CancellationToken ct) => chores.VerifyAsync(id, ct);

    [HttpPost("{id:guid}/return")]
    public Task<ChoreDto> Return(Guid id, ReturnChoreRequest? request, CancellationToken ct) => chores.ReturnAsync(id, request?.Note, ct);

    // ---- Repeating chores ---------------------------------------------------------

    [HttpGet("series")]
    public Task<IReadOnlyList<ChoreSeriesDto>> ListSeries(CancellationToken ct) => chores.ListSeriesAsync(ct);

    [HttpPut("series/{seriesId:guid}")]
    public Task<ChoreSeriesDto> UpdateSeries(Guid seriesId, ChoreRequest request, CancellationToken ct) => chores.UpdateSeriesAsync(seriesId, request, ct);

    [HttpDelete("series/{seriesId:guid}")]
    public async Task<IActionResult> DeleteSeries(Guid seriesId, CancellationToken ct)
    {
        await chores.DeleteSeriesAsync(seriesId, ct);
        return NoContent();
    }

    // ---- Templates -----------------------------------------------------------------

    [HttpGet("templates")]
    public Task<IReadOnlyList<ChoreTemplateDto>> ListTemplates(CancellationToken ct) => chores.ListTemplatesAsync(ct);

    [HttpPost("templates")]
    public Task<ChoreTemplateDto> CreateTemplate(ChoreTemplateRequest request, CancellationToken ct) => chores.CreateTemplateAsync(request, ct);

    [HttpPut("templates/{id:guid}")]
    public Task<ChoreTemplateDto> UpdateTemplate(Guid id, ChoreTemplateRequest request, CancellationToken ct) => chores.UpdateTemplateAsync(id, request, ct);

    [HttpDelete("templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id, CancellationToken ct)
    {
        await chores.DeleteTemplateAsync(id, ct);
        return NoContent();
    }
}
