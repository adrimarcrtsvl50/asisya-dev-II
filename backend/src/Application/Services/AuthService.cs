using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using FluentValidation;

namespace Asisya.Application.Services;

public sealed class AuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwords;
    private readonly IJwtTokenGenerator _tokens;
    private readonly IValidator<LoginRequest> _validator;

    public AuthService(
        IUserRepository users,
        IPasswordHasher passwords,
        IJwtTokenGenerator tokens,
        IValidator<LoginRequest> validator)
    {
        _users = users;
        _passwords = passwords;
        _tokens = tokens;
        _validator = validator;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationFailedException(validation);
        }

        var username = request.Username.Trim();
        var user = await _users.GetByUsernameAsync(username, cancellationToken);
        if (user is null || !_passwords.Verify(user.PasswordHash, request.Password))
        {
            throw new UnauthorizedAppException("Usuario o contraseña incorrectos.");
        }

        var token = _tokens.Create(user);
        return new LoginResponse(token.AccessToken, token.ExpiresAt, "Bearer", user.Username, user.Role);
    }
}
