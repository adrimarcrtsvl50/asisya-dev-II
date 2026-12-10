namespace Asisya.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    /// <summary>
    /// Confirma los cambios pendientes. Las violaciones de unicidad o de clave foránea se traducen a
    /// <see cref="Common.ConflictException"/> y los choques de concurrencia a <see cref="Common.PreconditionFailedException"/>.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
