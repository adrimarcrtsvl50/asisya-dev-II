using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

public interface IBulkJobRepository
{
    Task AddAsync(BulkJob job, CancellationToken cancellationToken);

    Task<BulkJob?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Toma de forma atómica el trabajo pendiente más antiguo (o uno cuyo arrendamiento venció).
    /// Dos instancias que compiten nunca reciben el mismo trabajo. Si el trabajo devuelto ya está
    /// <see cref="Domain.Enums.BulkJobStatus.Loaded"/>, sus filas están guardadas y solo falta cerrarlo.
    /// </summary>
    Task<BulkJob?> TryClaimNextAsync(TimeSpan lease, int maxAttempts, CancellationToken cancellationToken);

    /// <summary>
    /// Cierra un trabajo cuyas filas ya están guardadas. No exige ser el titular: cerrar dos veces
    /// el mismo trabajo no cambia nada.
    /// </summary>
    Task<bool> MarkCompletedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Marca el trabajo como fallido si quien llama sigue siendo su titular.</summary>
    Task<bool> MarkFailedAsync(Guid id, Guid leaseToken, string reason, CancellationToken cancellationToken);

    /// <summary>
    /// Devuelve el trabajo a la cola si quien llama sigue siendo su titular.
    /// Con <paramref name="refundAttempt"/> el intento no cuenta (apagado ordenado de la instancia).
    /// </summary>
    Task<bool> ReleaseAsync(Guid id, Guid leaseToken, bool refundAttempt, CancellationToken cancellationToken);
}
