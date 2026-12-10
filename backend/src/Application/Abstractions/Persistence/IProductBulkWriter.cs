using Asisya.Domain.Entities;

namespace Asisya.Application.Abstractions.Persistence;

/// <summary>
/// Inserta productos en bloque. Cada llamada es atómica: o entran todos los productos o no entra ninguno.
/// La secuencia se recorre una sola vez y puede generarse sobre la marcha.
/// </summary>
public interface IProductBulkWriter
{
    Task<int> WriteAsync(IEnumerable<Product> products, CancellationToken cancellationToken);

    /// <summary>
    /// Inserta los productos y marca el trabajo como completado en la misma transacción.
    /// Si quien llama ya no es titular del trabajo, no se inserta nada.
    /// </summary>
    Task<BulkJobWriteResult> WriteForJobAsync(
        Guid jobId,
        Guid leaseToken,
        IEnumerable<Product> products,
        CancellationToken cancellationToken);
}

public sealed record BulkJobWriteResult(bool Completed, int Inserted, long ElapsedMilliseconds);
