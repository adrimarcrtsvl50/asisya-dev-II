using Asisya.Domain.Entities;

namespace Asisya.Application.Catalog;

/// <summary>Genera productos de ejemplo repartidos entre las categorías y proveedores indicados.</summary>
public static class RandomProductFactory
{
    private const long TicksPerMicrosecond = 10;

    private static readonly string[] ServerModels = ["ProLiant", "PowerEdge", "ThinkSystem", "EdgeCompute", "HyperScale"];
    private static readonly string[] CloudModels = ["CloudNode", "CoreCluster", "Atlas", "Titan", "Nova"];
    private static readonly string[] Regions = ["bogota", "madrid", "virginia", "frankfurt", "saopaulo"];

    /// <summary>
    /// Devuelve una secuencia perezosa: los productos se crean a medida que se recorren,
    /// así una carga de 100.000 filas no necesita tenerlas todas en memoria.
    /// </summary>
    public static IEnumerable<Product> Generate(
        int count,
        IReadOnlyList<CategorySummary> categories,
        IReadOnlyList<Guid> supplierIds,
        DateTime createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(supplierIds);
        if (categories.Count == 0)
        {
            throw new ArgumentException("Se necesita al menos una categoría.", nameof(categories));
        }

        if (supplierIds.Count == 0)
        {
            throw new ArgumentException("Se necesita al menos un proveedor.", nameof(supplierIds));
        }

        return Iterate(count, categories, supplierIds, createdAt);
    }

    public static Product Create(CategorySummary category, Guid supplierId, int sequence, DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(category);

        var isCloud = category.Name.Contains("CLOUD", StringComparison.OrdinalIgnoreCase);
        var models = isCloud ? CloudModels : ServerModels;
        var model = models[sequence % models.Length];
        var region = Regions[sequence % Regions.Length];
        var price = isCloud
            ? (decimal)(15 + (Random.Shared.NextDouble() * 480))
            : (decimal)(800 + (Random.Shared.NextDouble() * 12_000));

        var data = new ProductData
        {
            ProductName = $"{model} {region}-{sequence + 1}",
            SupplierId = supplierId,
            CategoryId = category.Id,
            QuantityPerUnit = isCloud ? "1 instancia / hora" : "1U rack",
            UnitPrice = price,
            UnitsInStock = Random.Shared.Next(0, 250),
            UnitsOnOrder = sequence % 5,
            ReorderLevel = 10,
            Discontinued = sequence % 17 == 0
        };

        return Product.Create(Guid.NewGuid(), data, createdAt.AddTicks(sequence * TicksPerMicrosecond));
    }

    private static IEnumerable<Product> Iterate(
        int count,
        IReadOnlyList<CategorySummary> categories,
        IReadOnlyList<Guid> supplierIds,
        DateTime createdAt)
    {
        for (var sequence = 0; sequence < count; sequence++)
        {
            yield return Create(
                categories[sequence % categories.Count],
                supplierIds[sequence % supplierIds.Count],
                sequence,
                createdAt);
        }
    }
}
