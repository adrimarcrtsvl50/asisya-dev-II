using Asisya.Domain.Exceptions;
using Asisya.Domain.Security;

namespace Asisya.Domain.Entities;

public sealed class UserAccount
{
    public const int UsernameMaxLength = 80;

    private UserAccount()
    {
    }

    public Guid Id { get; private set; }

    public string Username { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public string Role { get; private set; } = Roles.Reader;

    public DateTime CreatedAt { get; private set; }

    public static UserAccount Create(Guid id, string username, string passwordHash, string role, DateTime createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El identificador de la cuenta es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(username))
        {
            throw new DomainException("El nombre de usuario es obligatorio.");
        }

        if (username.Trim().Length > UsernameMaxLength)
        {
            throw new DomainException($"El nombre de usuario admite hasta {UsernameMaxLength} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("La cuenta necesita una contraseña cifrada.");
        }

        if (!Roles.IsKnown(role))
        {
            throw new DomainException($"El rol '{role}' no existe.");
        }

        return new UserAccount
        {
            Id = id,
            Username = username.Trim(),
            PasswordHash = passwordHash,
            Role = role,
            CreatedAt = createdAt
        };
    }
}
