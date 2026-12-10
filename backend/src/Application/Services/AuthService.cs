using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using FluentValidation;

namespace Asisya.Application.Services;

public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher passwords,
    IJwtTokenGenerator tokens,
    IValidator<LoginRequest> validator)
{
    private const string InvalidCredentials = "Usuario o contraseña incorrectos.";

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await validator.EnsureValidAsync(request, cancellationToken);

        var user = await users.FindByUsernameAsync(request.Username.Trim(), cancellationToken);
        if (user is null)
        {
            // Mismo trabajo que una verificación real: el tiempo de respuesta no delata si el usuario existe.
            _ = passwords.Hash(request.Password);
            throw new UnauthorizedAppException(InvalidCredentials);
        }

        if (!passwords.Verify(user.PasswordHash, request.Password))
        {
            throw new UnauthorizedAppException(InvalidCredentials);
        }

        var token = tokens.Create(user);
        return new LoginResponse(token.AccessToken, token.ExpiresAt, "Bearer", user.Username, user.Role);
    }
}
