using System.Data;
using Asisya.Application.Catalog;
using Asisya.Domain.Entities;
using Asisya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Asisya.Infrastructure.Services;

public sealed class ProductBulkSeeder
{
    public async Task<int> InsertAsync(
        AsisyaDbContext db,
        IReadOnlyList<Product> products,
        CancellationToken cancellationToken)
    {
        if (products.Count == 0)
        {
            return 0;
        }

        var previousAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        var inserted = 0;

        try
        {
            for (var offset = 0; offset < products.Count; offset += CatalogRules.BulkBatchSize)
            {
                var count = Math.Min(CatalogRules.BulkBatchSize, products.Count - offset);
                var batch = products is List<Product> list
                    ? list.GetRange(offset, count)
                    : products.Skip(offset).Take(count).ToList();
                inserted += await CopyAsync(db, batch, cancellationToken);
                db.ChangeTracker.Clear();
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }

        return inserted;
    }

    private static async Task<int> CopyAsync(
        AsisyaDbContext db,
        IReadOnlyList<Product> products,
        CancellationToken cancellationToken)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using (var importer = await connection.BeginBinaryImportAsync(
                """
                COPY products (id, product_name, supplier_id, category_id, quantity_per_unit, unit_price, units_in_stock, units_on_order, reorder_level, discontinued, created_at)
                FROM STDIN (FORMAT BINARY)
                """,
                cancellationToken))
            {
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
                }

                await importer.CompleteAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return products.Count;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
