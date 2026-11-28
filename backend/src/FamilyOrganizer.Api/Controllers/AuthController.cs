using FamilyOrganizer.Api.Auth;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Households;
using FamilyOrganizer.Application.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FamilyOrganizer.Api.Controllers;

public record PinLoginRequest(Guid UserId, string Pin);

public record PasswordLoginRequest(string Username, string Password);

public record ChangePinRequest(string CurrentPin, string NewPin);

public record SessionDto(
    MemberDto? User,
    bool IsDisplayDevice,
    bool IsPasswordSession,
    bool SetupRequired,
    HouseholdDto? Household,
    string? HouseholdName);

[ApiController]
[Route("api/auth")]
public class AuthController(
    AuthService auth,
    SetupService setup,
    HouseholdService household,
    ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Family members for the login screen.</summary>
    [AllowAnonymous]
    [HttpGet("members")]
    public Task<IReadOnlyList<MemberDto>> Members(CancellationToken ct) => auth.ListMembersAsync(ct);

    [AllowAnonymous]
    [HttpGet("me")]
    public async Task<SessionDto> Me(CancellationToken ct)
    {
        var user = await currentUser.GetUserAsync(ct);
        var settings = household.Get();
        // Full settings only for people/devices that may read family data.
        var canRead = user is not null || currentUser.IsDisplayDevice;
        return new SessionDto(
            user is null ? null : MemberDto.From(user),
            currentUser.IsDisplayDevice,
            user is not null && currentUser.IsPasswordSession,
            await setup.IsSetupRequiredAsync(ct),
            canRead ? settings : null,
            settings?.Name);
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("pin")]
    public async Task<SessionDto> LoginWithPin(PinLoginRequest request, CancellationToken ct)
    {
        var user = await auth.VerifyPinAsync(request.UserId, request.Pin, ct);
        await HttpContext.SignInUserAsync(user, AppClaims.MethodPin, currentUser.IsDisplayDevice);
        return await SessionAfterSignIn(user, false, ct);
    }

    /// <summary>Admin login; also used to "unlock" admin areas from a PIN session.</summary>
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("password")]
    public async Task<SessionDto> LoginWithPassword(PasswordLoginRequest request, CancellationToken ct)
    {
        var user = await auth.VerifyPasswordAsync(request.Username, request.Password, ct);
        await HttpContext.SignInUserAsync(user, AppClaims.MethodPassword, currentUser.IsDisplayDevice);
        return await SessionAfterSignIn(user, true, ct);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(AuthSchemes.User);
        return NoContent();
    }

    [HttpPut("pin")]
    public async Task<IActionResult> ChangePin(ChangePinRequest request, CancellationToken ct)
    {
        await auth.ChangeOwnPinAsync(request.CurrentPin, request.NewPin, ct);
        return NoContent();
    }

    private async Task<SessionDto> SessionAfterSignIn(Domain.Users.User user, bool isPassword, CancellationToken ct) =>
        new(MemberDto.From(user), currentUser.IsDisplayDevice, isPassword, await setup.IsSetupRequiredAsync(ct), household.Get(), household.Get()?.Name);
}
