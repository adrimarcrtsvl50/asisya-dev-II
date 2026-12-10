using Asisya.Application.Abstractions.Security;
using Microsoft.AspNetCore.Identity;

namespace Asisya.Infrastructure.Security;

public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<UserAccountMarker> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(UserAccountMarker.Instance, password);

    public bool Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(UserAccountMarker.Instance, passwordHash, password) != PasswordVerificationResult.Failed;

    private sealed class UserAccountMarker
    {
        public static readonly UserAccountMarker Instance = new();
    }
}
