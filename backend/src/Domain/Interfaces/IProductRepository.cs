using Asisya.Domain.Entities;

namespace Asisya.Domain.Interfaces;

public interface IProductRepository
{
    Task<Product?> GetTrackedByIdAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(Product product, CancellationToken cancellationToken);

    void Remove(Product product);

    Task<int> BulkInsertAsync(IReadOnlyList<Product> products, CancellationToken cancellationToken);
}
