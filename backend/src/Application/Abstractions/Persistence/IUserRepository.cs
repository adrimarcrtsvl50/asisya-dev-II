using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface IUserRepository
{
    /// <summary>Busca la cuenta sin distinguir mayúsculas de minúsculas.</summary>
    Task<UserAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken);
}
