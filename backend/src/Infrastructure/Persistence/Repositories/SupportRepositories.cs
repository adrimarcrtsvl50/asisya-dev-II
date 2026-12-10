using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Common;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class SupplierRepository(AsisyaDbContext db) : ISupplierRepository
{
    public async Task<IReadOnlyList<Supplier>> ListAsync(CancellationToken cancellationToken) =>
        await db.Suppliers.AsNoTracking().OrderBy(supplier => supplier.CompanyName).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListIdsAsync(CancellationToken cancellationToken) =>
        await db.Suppliers.OrderBy(supplier => supplier.CompanyName).Select(supplier => supplier.Id).ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Suppliers.AnyAsync(supplier => supplier.Id == id, cancellationToken);
}

public sealed class UserRepository(AsisyaDbContext db) : IUserRepository
{
    public Task<UserAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(username);

        var pattern = LikePattern.Exact(username.Trim());
        return db.Users.AsNoTracking().FirstOrDefaultAsync(user => EF.Functions.ILike(user.Username, pattern, LikePattern.EscapeCharacter), cancellationToken);
    }
}

public sealed class UnitOfWork(AsisyaDbContext db) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new PreconditionFailedException(
                "El registro fue modificado por otra operación. Vuelve a cargarlo e inténtalo de nuevo.", exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException("Ya existe un registro con esos datos.", exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw new ConflictException("La operación afecta a registros que otros datos están usando.", exception);
        }
    }
}
