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
    /// Inserta los productos y deja el trabajo como cargado en la misma transacción.
    /// Si quien llama ya no es titular del trabajo, no se inserta nada.
    /// </summary>
    Task<BulkJobWriteResult> WriteForJobAsync(
        Guid jobId,
        Guid leaseToken,
        IEnumerable<Product> products,
        CancellationToken cancellationToken);

    /// <summary>
    /// Mantenimiento posterior a una carga: deja la tabla lista para que las consultas siguientes usen los
    /// índices sin esperar a las tareas automáticas de la base. No es parte de la carga: si falla, los datos
    /// ya están guardados.
    /// </summary>
    Task RefreshStatisticsAsync(int insertedRows, CancellationToken cancellationToken);
}

/// <param name="Committed">Indica si las filas quedaron confirmadas a nombre de quien llamó.</param>
public sealed record BulkJobWriteResult(bool Committed, int Inserted, long ElapsedMilliseconds);
