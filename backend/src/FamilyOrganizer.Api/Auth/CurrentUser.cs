using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Api.Auth;

public class CurrentUser(IHttpContextAccessor accessor, IAppDbContext db) : ICurrentUser
{
    private User? _user;
    private bool _loaded;

    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirst(AppClaims.UserId)?.Value, out var id) ? id : null;

    public bool IsDisplayDevice => Principal?.HasClaim(c => c.Type == AppClaims.DisplayDeviceId) == true;

    public bool IsPasswordSession => Principal?.FindFirst(AppClaims.AuthMethod)?.Value == AppClaims.MethodPassword;

    public string? ConfirmationPin =>
        accessor.HttpContext?.Request.Headers.TryGetValue("X-Confirm-Pin", out var pin) == true ? pin.ToString() : null;

    public async Task<User?> GetUserAsync(CancellationToken ct = default)
    {
        if (_loaded) return _user;
        _loaded = true;
        if (UserId is { } id)
            _user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id && u.IsActive, ct);
        return _user;
    }
}
