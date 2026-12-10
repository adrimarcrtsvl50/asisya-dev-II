using System.Security.Claims;
using System.Text;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Asisya.Infrastructure.Security;

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider clock) : IJwtTokenGenerator
{
    public const string RoleClaim = "role";

    public const string NameClaim = "name";

    private readonly JsonWebTokenHandler _handler = new();

    public AuthToken Create(UserAccount user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var settings = options.Value;
        var issuedAt = clock.GetUtcNow().UtcDateTime;
        var expiresAt = issuedAt.Add(settings.Lifetime);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(NameClaim, user.Username),
                new Claim(RoleClaim, user.Role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
            ]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)),
                SecurityAlgorithms.HmacSha256)
        };

        return new AuthToken(_handler.CreateToken(descriptor), expiresAt);
    }
}
