namespace Asisya.Application.Catalog;

public sealed record BulkExecutionResult(int Created, long ElapsedMilliseconds, string Strategy);

public static class CatalogRules
{
    public const int BulkBatchSize = 2500;

    public const int MaxBulkQuantity = 100_000;

    public static readonly string[] BulkCategories = ["SERVIDORES", "CLOUD"];
}
