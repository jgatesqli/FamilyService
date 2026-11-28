using System.Security.Claims;
using FamilyOrganizer.Domain.Users;
using Microsoft.AspNetCore.Authentication;

namespace FamilyOrganizer.Api.Auth;

public static class SessionSignIn
{
    /// <summary>Personal devices stay logged in; family displays get a short absolute cap (the UI also logs out on idle).</summary>
    public static readonly TimeSpan PersonalSessionLength = TimeSpan.FromDays(30);
    public static readonly TimeSpan DisplaySessionCap = TimeSpan.FromMinutes(30);

    public static Task SignInUserAsync(this HttpContext context, User user, string method, bool onDisplayDevice)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(AppClaims.UserId, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(AppClaims.AuthMethod, method),
            ],
            AuthSchemes.User);

        var properties = new AuthenticationProperties
        {
            IsPersistent = !onDisplayDevice,
            AllowRefresh = !onDisplayDevice,
            ExpiresUtc = DateTimeOffset.UtcNow.Add(onDisplayDevice ? DisplaySessionCap : PersonalSessionLength),
        };
        return context.SignInAsync(AuthSchemes.User, new ClaimsPrincipal(identity), properties);
    }
}
