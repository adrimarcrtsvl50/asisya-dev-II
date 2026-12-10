using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface IUserRepository
{
    Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken cancellationToken);
}
