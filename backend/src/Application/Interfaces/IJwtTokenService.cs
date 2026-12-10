using Asisya.Application.Dtos;

namespace Asisya.Application.Interfaces;

public interface IJwtTokenService
{
    AuthToken GenerateToken(string username, string role, Guid userId);
}
