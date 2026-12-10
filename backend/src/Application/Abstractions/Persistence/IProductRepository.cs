using Asisya.Application.Catalog;
using Asisya.Application.Common;
using DomainProductRepository = Asisya.Domain.Interfaces.IProductRepository;

namespace Asisya.Application.Abstractions.Persistence;

public interface IProductRepository : DomainProductRepository
{
    Task<(IReadOnlyList<ProductReadModel> Items, int TotalCount)> SearchAsync(ProductQuery query, CancellationToken cancellationToken);

    Task<ProductReadModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
