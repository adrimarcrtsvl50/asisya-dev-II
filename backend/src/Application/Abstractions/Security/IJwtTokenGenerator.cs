using Asisya.Application.Dtos;
using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Security;

public interface IJwtTokenGenerator
{
    AuthToken Create(UserAccount user);
}
