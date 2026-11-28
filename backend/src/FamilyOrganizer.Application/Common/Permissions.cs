using FamilyOrganizer.Domain.Users;

namespace FamilyOrganizer.Application.Common;

public static class Permissions
{
    public static async Task<User> RequireUserAsync(this ICurrentUser current, CancellationToken ct = default) =>
        await current.GetUserAsync(ct) ?? throw new UnauthorizedException();

    public static async Task<User> RequireParentAsync(this ICurrentUser current, CancellationToken ct = default)
    {
        var user = await current.RequireUserAsync(ct);
        if (!user.IsParent) throw new ForbiddenException("Only parents can do that.");
        return user;
    }

    /// <summary>Admin-only areas require an admin who signed in with their password, not just a PIN.</summary>
    public static async Task<User> RequireAdminAsync(this ICurrentUser current, CancellationToken ct = default)
    {
        var user = await current.RequireUserAsync(ct);
        if (!user.IsAdmin) throw new ForbiddenException("Only administrators can do that.");
        if (!current.IsPasswordSession) throw new AppException(403, "ADMIN_PASSWORD_REQUIRED");
        return user;
    }
}
