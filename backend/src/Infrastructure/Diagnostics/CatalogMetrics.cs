using System.Diagnostics.Metrics;

namespace Asisya.Infrastructure.Diagnostics;

/// <summary>Métricas propias del catálogo. Las recoge OpenTelemetry por el nombre del medidor.</summary>
public static class CatalogMetrics
{
    public const string MeterName = "Asisya.Catalog";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> CacheRequests =
        Meter.CreateCounter<long>("asisya.cache.requests", description: "Lecturas de caché por región y resultado.");

    private static readonly Counter<long> ProductsInserted =
        Meter.CreateCounter<long>("asisya.bulk.products_inserted", description: "Productos insertados por cargas masivas.");

    private static readonly Histogram<double> BulkDuration =
        Meter.CreateHistogram<double>("asisya.bulk.duration", unit: "ms", description: "Duración de cada carga masiva.");

    public static void CacheHit(string region) => RecordCache(region, "hit");

    public static void CacheMiss(string region) => RecordCache(region, "miss");

    public static void BulkLoad(int inserted, double elapsedMilliseconds)
    {
        ProductsInserted.Add(inserted);
        BulkDuration.Record(elapsedMilliseconds);
    }

    private static void RecordCache(string region, string result) =>
        CacheRequests.Add(
            1,
            new KeyValuePair<string, object?>("region", region),
            new KeyValuePair<string, object?>("result", result));
}
