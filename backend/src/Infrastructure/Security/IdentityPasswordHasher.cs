using Asisya.Application.Abstractions.Security;
using Microsoft.AspNetCore.Identity;

namespace Asisya.Infrastructure.Security;

/// <summary>Contraseñas con el algoritmo de ASP.NET Core Identity (PBKDF2 con sal por contraseña).</summary>
public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<AccountMarker> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(AccountMarker.Instance, password);

    public bool Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(AccountMarker.Instance, passwordHash, password) != PasswordVerificationResult.Failed;

    private sealed class AccountMarker
    {
        public static readonly AccountMarker Instance = new();
    }
}
