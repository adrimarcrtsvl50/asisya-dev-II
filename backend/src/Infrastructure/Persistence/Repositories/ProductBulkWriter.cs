using System.Diagnostics;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Common;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.Infrastructure.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Asisya.Infrastructure.Persistence.Repositories;

/// <summary>
/// Inserción masiva con el protocolo <c>COPY</c> binario de PostgreSQL: una conexión, una transacción y un
/// único <c>COPY</c> por carga. Los productos se envían a medida que se generan, sin acumularlos en memoria.
/// Si algo falla antes del <c>COMMIT</c>, no queda ninguna fila.
/// </summary>
public sealed class ProductBulkWriter(NpgsqlDataSource dataSource, ILogger<ProductBulkWriter> logger) : IProductBulkWriter
{
    /// <summary>A partir de este tamaño, la carga refresca las estadísticas de la tabla al terminar.</summary>
    public const int RefreshStatisticsFrom = 10_000;

    private const string CopyCommand =
        "COPY products (id, product_name, supplier_id, category_id, quantity_per_unit, unit_price, units_in_stock, "
        + "units_on_order, reorder_level, discontinued, created_at) FROM STDIN (FORMAT BINARY)";

    private const string CompleteJobCommand =
        """
        UPDATE bulk_jobs
        SET status = @completed, inserted_count = @inserted, elapsed_ms = @elapsed, finished_at = now(),
            error = NULL, lease_token = NULL, locked_until = NULL
        WHERE id = @id AND lease_token = @lease AND status = @running
        """;

    private static readonly TimeSpan ImportTimeout = TimeSpan.FromMinutes(5);

    public async Task<int> WriteAsync(IEnumerable<Product> products, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(products);

        var watch = Stopwatch.StartNew();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var inserted = await CopyAsync(connection, products, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        await RefreshStatisticsAsync(connection, inserted, cancellationToken);
        CatalogMetrics.BulkLoad(inserted, watch.Elapsed.TotalMilliseconds);
        return inserted;
    }

    public async Task<BulkJobWriteResult> WriteForJobAsync(
        Guid jobId,
        Guid leaseToken,
        IEnumerable<Product> products,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(products);

        var watch = Stopwatch.StartNew();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var inserted = await CopyAsync(connection, products, cancellationToken);
        watch.Stop();

        // El cierre del trabajo va en la misma transacción que las filas. Si esta instancia ya no es la
        // titular (venció el arrendamiento y otra lo retomó), la actualización no afecta filas y se deshace todo.
        await using var command = new NpgsqlCommand(CompleteJobCommand, connection, transaction);
        command.Parameters.AddWithValue("completed", (int)BulkJobStatus.Completed);
        command.Parameters.AddWithValue("running", (int)BulkJobStatus.Running);
        command.Parameters.AddWithValue("inserted", inserted);
        command.Parameters.AddWithValue("elapsed", watch.ElapsedMilliseconds);
        command.Parameters.AddWithValue("id", jobId);
        command.Parameters.AddWithValue("lease", leaseToken);

        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new BulkJobWriteResult(false, 0, watch.ElapsedMilliseconds);
        }

        await transaction.CommitAsync(cancellationToken);
        await RefreshStatisticsAsync(connection, inserted, cancellationToken);
        CatalogMetrics.BulkLoad(inserted, watch.Elapsed.TotalMilliseconds);
        return new BulkJobWriteResult(true, inserted, watch.ElapsedMilliseconds);
    }

    /// <summary>
    /// Tras una carga grande, las estadísticas con las que PostgreSQL elige los planes quedan desfasadas
    /// hasta que pasa el autovacuum. Se refrescan aquí para que las consultas siguientes ya usen los
    /// índices. La carga está confirmada antes de este paso: si falla, solo se registra.
    /// </summary>
    private async Task RefreshStatisticsAsync(NpgsqlConnection connection, int inserted, CancellationToken cancellationToken)
    {
        if (inserted < RefreshStatisticsFrom)
        {
            return;
        }

        try
        {
            await using var command = new NpgsqlCommand("ANALYZE products", connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is NpgsqlException or OperationCanceledException)
        {
            logger.LogWarning(exception, "No se pudieron refrescar las estadísticas de products tras la carga.");
        }
    }

    private static async Task<int> CopyAsync(
        NpgsqlConnection connection,
        IEnumerable<Product> products,
        CancellationToken cancellationToken)
    {
        var count = 0;
        try
        {
            // Si se sale de este bloque sin CompleteAsync, el COPY se cancela y el servidor descarta las filas.
            await using var importer = await connection.BeginBinaryImportAsync(CopyCommand, cancellationToken);
            importer.Timeout = ImportTimeout;

            foreach (var product in products)
            {
                await importer.StartRowAsync(cancellationToken);
                await importer.WriteAsync(product.Id, NpgsqlDbType.Uuid, cancellationToken);
                await importer.WriteAsync(product.ProductName, NpgsqlDbType.Varchar, cancellationToken);
                await importer.WriteAsync(product.SupplierId, NpgsqlDbType.Uuid, cancellationToken);
                await importer.WriteAsync(product.CategoryId, NpgsqlDbType.Uuid, cancellationToken);
                await importer.WriteAsync(product.QuantityPerUnit, NpgsqlDbType.Varchar, cancellationToken);
                await importer.WriteAsync(product.UnitPrice, NpgsqlDbType.Numeric, cancellationToken);
                await importer.WriteAsync(product.UnitsInStock, NpgsqlDbType.Integer, cancellationToken);
                await importer.WriteAsync(product.UnitsOnOrder, NpgsqlDbType.Integer, cancellationToken);
                await importer.WriteAsync(product.ReorderLevel, NpgsqlDbType.Integer, cancellationToken);
                await importer.WriteAsync(product.Discontinued, NpgsqlDbType.Boolean, cancellationToken);
                await importer.WriteAsync(product.CreatedAt, NpgsqlDbType.TimestampTz, cancellationToken);
                count++;
            }

            await importer.CompleteAsync(cancellationToken);
        }
        catch (PostgresException exception)
            when (exception.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.UniqueViolation)
        {
            throw new ConflictException("La carga hace referencia a datos que ya no existen o repite registros.", exception);
        }

        return count;
    }
}
