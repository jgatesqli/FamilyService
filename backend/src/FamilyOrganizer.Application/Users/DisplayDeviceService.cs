using System.Security.Cryptography;
using System.Text;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Users;

public record DisplayDeviceDto(Guid Id, string Name, DateTime CreatedAtUtc, DateTime? LastSeenAtUtc);

public record RegisterDisplayRequest(string Name);

/// <summary>Registers browsers (e.g. the kitchen screen) as family displays that can read without a login.</summary>
[Service]
public class DisplayDeviceService(IAppDbContext db, ICurrentUser currentUser, IAuditLog audit)
{
    /// <summary>Creates a device and returns the raw token to store in the browser's cookie.</summary>
    public async Task<(DisplayDeviceDto Device, string Token)> RegisterAsync(string? name, CancellationToken ct)
    {
        var admin = await currentUser.RequireAdminAsync(ct);
        name = string.IsNullOrWhiteSpace(name) ? "Family display" : name.Trim();
        if (name.Length > 60) throw new ValidationException("Name is too long.");

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var device = new DisplayDevice { Name = name, TokenHash = HashToken(token), CreatedByUserId = admin.Id };
        db.Set<DisplayDevice>().Add(device);
        await audit.RecordAsync("display.registered", "DisplayDevice", device.Id, $"Registered family display \"{name}\"", ct);
        await db.SaveChangesAsync(ct);
        return (ToDto(device), token);
    }

    public async Task<IReadOnlyList<DisplayDeviceDto>> ListAsync(CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        return await db.Set<DisplayDevice>().AsNoTracking()
            .Where(d => d.RevokedAtUtc == null)
            .OrderBy(d => d.CreatedAtUtc)
            .Select(d => new DisplayDeviceDto(d.Id, d.Name, d.CreatedAtUtc, d.LastSeenAtUtc))
            .ToListAsync(ct);
    }

    public async Task RevokeAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var device = await db.Set<DisplayDevice>().FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException();
        device.RevokedAtUtc = DateTime.UtcNow;
        await audit.RecordAsync("display.revoked", "DisplayDevice", device.Id, $"Removed family display \"{device.Name}\"", ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Validates a token from a cookie; updates last-seen at most every 5 minutes.</summary>
    public async Task<DisplayDevice?> ValidateTokenAsync(string token, CancellationToken ct)
    {
        var hash = HashToken(token);
        var device = await db.Set<DisplayDevice>().FirstOrDefaultAsync(d => d.TokenHash == hash && d.RevokedAtUtc == null, ct);
        if (device is not null && (device.LastSeenAtUtc is null || device.LastSeenAtUtc < DateTime.UtcNow.AddMinutes(-5)))
        {
            device.LastSeenAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return device;
    }

    public static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static DisplayDeviceDto ToDto(DisplayDevice d) => new(d.Id, d.Name, d.CreatedAtUtc, d.LastSeenAtUtc);
}
