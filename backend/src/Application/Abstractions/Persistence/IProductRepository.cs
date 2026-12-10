using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface IProductRepository
{
    Task<(IReadOnlyList<ProductReadModel> Items, int TotalCount)> SearchAsync(ProductQuery query, CancellationToken cancellationToken);

    Task<ProductReadModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Product?> GetTrackedByIdAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(Product product, CancellationToken cancellationToken);

    void Remove(Product product);

    Task<int> BulkInsertAsync(IReadOnlyList<Product> products, CancellationToken cancellationToken);
}
