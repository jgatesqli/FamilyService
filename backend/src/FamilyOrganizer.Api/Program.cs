using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FamilyOrganizer.Api.Auth;
using FamilyOrganizer.Api.Infrastructure;
using FamilyOrganizer.Api.Realtime;
using FamilyOrganizer.Application;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHttpContextAccessor();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<IChangeNotifier, SignalRChangeNotifier>();

// Authentication: a per-person cookie plus a family-display cookie, merged by the Combined scheme.
builder.Services
    .AddAuthentication(o =>
    {
        o.DefaultScheme = AuthSchemes.Combined;
        o.DefaultSignInScheme = AuthSchemes.User;
        o.DefaultSignOutScheme = AuthSchemes.User;
    })
    .AddCookie(AuthSchemes.User, o =>
    {
        o.Cookie.Name = AuthSchemes.UserCookieName;
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.SlidingExpiration = true;
        o.ExpireTimeSpan = SessionSignIn.PersonalSessionLength;
    })
    .AddScheme<AuthenticationSchemeOptions, DisplayAuthenticationHandler>(AuthSchemes.Display, null)
    .AddScheme<AuthenticationSchemeOptions, CombinedAuthenticationHandler>(AuthSchemes.Combined, null);

// Every endpoint requires a logged-in person or a family display unless marked [AllowAnonymous].
// Writes are further restricted in the application services (RequireUser/Parent/Admin).
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder(AuthSchemes.Combined).RequireAuthenticatedUser().Build())
    .SetDefaultPolicy(new AuthorizationPolicyBuilder(AuthSchemes.Combined).RequireAuthenticatedUser().Build());

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, ct) => new ValueTask(ctx.HttpContext.Response.WriteAsJsonAsync(new { message = "Too many attempts. Please wait a minute." }, ct));
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1) }));
});

// Caddy terminates TLS in front of the app; trust its forwarded headers.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// Photo uploads (25 MB each, several at once).
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 200 * 1024 * 1024);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 200 * 1024 * 1024);

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.UseForwardedHeaders();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapControllers();
app.MapHub<ChangesHub>("/hubs/changes");
app.MapWatchMedia();
app.Map("/api/{**rest}", () => Results.NotFound(new { message = "Not found." })).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
