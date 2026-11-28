using System.Security.Claims;
using System.Text.Encodings.Web;
using FamilyOrganizer.Application.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FamilyOrganizer.Api.Auth;

public static class AuthSchemes
{
    /// <summary>Per-person session cookie, issued after PIN or password login.</summary>
    public const string User = "User";

    /// <summary>Long-lived cookie that marks a browser as a family display (kiosk).</summary>
    public const string Display = "Display";

    /// <summary>Default scheme: merges the user and display identities so both are visible on HttpContext.User.</summary>
    public const string Combined = "Combined";

    public const string UserCookieName = "fo_session";
    public const string DisplayCookieName = "fo_display";
}

public static class AppClaims
{
    public const string UserId = "fo:uid";
    public const string AuthMethod = "fo:amr";
    public const string DisplayDeviceId = "fo:display";

    public const string MethodPin = "pin";
    public const string MethodPassword = "pwd";
}

public class DisplayAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    DisplayDeviceService devices)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(AuthSchemes.DisplayCookieName, out var token) || string.IsNullOrEmpty(token))
            return AuthenticateResult.NoResult();

        var device = await devices.ValidateTokenAsync(token, Context.RequestAborted);
        if (device is null) return AuthenticateResult.NoResult();

        var identity = new ClaimsIdentity([new Claim(AppClaims.DisplayDeviceId, device.Id.ToString()), new Claim(ClaimTypes.Name, device.Name)], AuthSchemes.Display);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), AuthSchemes.Display));
    }
}

public class CombinedAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = await Context.AuthenticateAsync(AuthSchemes.User);
        var display = await Context.AuthenticateAsync(AuthSchemes.Display);

        var principal = new ClaimsPrincipal();
        if (user.Succeeded) principal.AddIdentities(user.Principal.Identities);
        if (display.Succeeded) principal.AddIdentities(display.Principal.Identities);
        if (!principal.Identities.Any()) return AuthenticateResult.NoResult();

        return AuthenticateResult.Success(new AuthenticationTicket(principal, AuthSchemes.Combined));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Response.WriteAsJsonAsync(new { message = "Please log in." });
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Response.WriteAsJsonAsync(new { message = "You don't have permission to do that." });
    }
}
