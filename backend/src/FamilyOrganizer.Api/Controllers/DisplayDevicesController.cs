using FamilyOrganizer.Api.Auth;
using FamilyOrganizer.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/display-devices")]
public class DisplayDevicesController(DisplayDeviceService devices) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<DisplayDeviceDto>> List(CancellationToken ct) => devices.ListAsync(ct);

    /// <summary>Marks this browser as a family display.</summary>
    [HttpPost]
    public async Task<DisplayDeviceDto> Register(RegisterDisplayRequest request, CancellationToken ct)
    {
        var (device, token) = await devices.RegisterAsync(request.Name, ct);
        Response.Cookies.Append(AuthSchemes.DisplayCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Expires = DateTimeOffset.UtcNow.AddYears(10),
        });
        return device;
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        await devices.RevokeAsync(id, ct);
        return NoContent();
    }

    /// <summary>Stops treating this browser as a family display.</summary>
    [AllowAnonymous]
    [HttpPost("forget")]
    public IActionResult Forget()
    {
        Response.Cookies.Delete(AuthSchemes.DisplayCookieName);
        return NoContent();
    }
}
