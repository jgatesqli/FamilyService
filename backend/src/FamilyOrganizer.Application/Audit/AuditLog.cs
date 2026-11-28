using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Audit;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Audit;

[Service]
public class AuditLog(IAppDbContext db, ICurrentUser currentUser) : IAuditLog
{
    public async Task RecordAsync(string action, string entityType, Guid? entityId, string summary, CancellationToken ct = default)
    {
        var user = await currentUser.GetUserAsync(ct);
        db.Set<AuditEntry>().Add(new AuditEntry
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            UserId = user?.Id,
            UserName = user?.Name ?? (currentUser.IsDisplayDevice ? "Family display" : "System"),
        });
    }
}

public record AuditEntryDto(Guid Id, DateTime TimestampUtc, Guid? UserId, string? UserName, string Action, string EntityType, Guid? EntityId, string Summary);

public record AuditPage(IReadOnlyList<AuditEntryDto> Items, int Total);

[Service]
public class AuditQueryService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<AuditPage> ListAsync(string? entityType, Guid? userId, int skip, int take, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        take = Math.Clamp(take, 1, 200);

        var query = db.Set<AuditEntry>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(a => a.EntityType == entityType);
        if (userId is not null) query = query.Where(a => a.UserId == userId);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Skip(skip)
            .Take(take)
            .Select(a => new AuditEntryDto(a.Id, a.TimestampUtc, a.UserId, a.UserName, a.Action, a.EntityType, a.EntityId, a.Summary))
            .ToListAsync(ct);
        return new AuditPage(items, total);
    }
}
