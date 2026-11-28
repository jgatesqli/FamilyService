using System.Text.RegularExpressions;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Application.Users;

/// <summary>Hashes PINs and passwords with ASP.NET Core Identity's PBKDF2 hasher.</summary>
[Service(ServiceLifetime.Singleton)]
public partial class CredentialHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string secret) => _hasher.HashPassword(user, secret);

    public bool Verify(User user, string hash, string secret) =>
        !string.IsNullOrEmpty(hash) && _hasher.VerifyHashedPassword(user, hash, secret) != PasswordVerificationResult.Failed;

    public static void ValidatePin(string? pin)
    {
        if (pin is null || !PinRegex().IsMatch(pin)) throw new ValidationException("PIN must be exactly 4 digits.");
    }

    public static void ValidatePassword(string? password)
    {
        if (password is null || password.Length < 8) throw new ValidationException("Password must be at least 8 characters.");
    }

    [GeneratedRegex(@"^\d{4}$")]
    private static partial Regex PinRegex();
}
