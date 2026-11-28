using FamilyOrganizer.Application.Audit;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/audit")]
public class AuditController(AuditQueryService audit) : ControllerBase
{
    [HttpGet]
    public Task<AuditPage> List(
        [FromQuery] string? entityType,
        [FromQuery] Guid? userId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken ct = default) =>
        audit.ListAsync(entityType, userId, skip, take, ct);
}
