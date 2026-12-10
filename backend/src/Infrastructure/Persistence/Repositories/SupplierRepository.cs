using Asisya.Application.Abstractions.Persistence;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class SupplierRepository : ISupplierRepository
{
    private readonly AsisyaDbContext _db;

    public SupplierRepository(AsisyaDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Supplier>> ListAsync(CancellationToken cancellationToken) =>
        await _db.Suppliers.AsNoTracking().OrderBy(supplier => supplier.CompanyName).ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Suppliers.AnyAsync(supplier => supplier.Id == id, cancellationToken);
}
