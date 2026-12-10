using Asisya.Application.Abstractions.Persistence;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AsisyaDbContext _db;

    public UnitOfWork(AsisyaDbContext db)
    {
        _db = db;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
        _db.SaveChangesAsync(cancellationToken);
}
