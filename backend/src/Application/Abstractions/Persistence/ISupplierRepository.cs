using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface ISupplierRepository
{
    Task<IReadOnlyList<Supplier>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListIdsAsync(CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);
}
