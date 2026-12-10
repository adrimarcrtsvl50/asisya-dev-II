using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface ICategoryRepository
{
    Task AddAsync(Category category, CancellationToken cancellationToken);

    Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Category>> GetByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken);
}
