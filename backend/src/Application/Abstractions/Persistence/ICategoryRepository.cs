using Asisya.Application.Catalog;
using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface ICategoryRepository
{
    Task AddAsync(Category category, CancellationToken cancellationToken);

    /// <summary>Comprueba el nombre sin distinguir mayúsculas de minúsculas.</summary>
    Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategorySummary>> ListAsync(CancellationToken cancellationToken);

    Task<CategorySummary?> GetSummaryAsync(Guid id, CancellationToken cancellationToken);

    Task<CategoryPicture?> GetPictureAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CategorySummary>> GetByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken);
}
