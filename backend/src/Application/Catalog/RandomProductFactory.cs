using Asisya.Domain.Entities;

namespace Asisya.Application.Catalog;

public static class RandomProductFactory
{
    private static readonly string[] ServerModels = ["ProLiant", "PowerEdge", "ThinkSystem", "EdgeCompute", "HyperScale"];
    private static readonly string[] CloudModels = ["CloudNode", "CoreCluster", "Atlas", "Titan", "Nova"];
    private static readonly string[] Regions = ["bogota", "madrid", "virginia", "frankfurt", "saopaulo"];

    public static Product Create(Category category, Supplier supplier, int sequence)
    {
        var isCloud = category.Name.Contains("CLOUD", StringComparison.OrdinalIgnoreCase);
        var models = isCloud ? CloudModels : ServerModels;
        var model = models[sequence % models.Length];
        var region = Regions[sequence % Regions.Length];
        var price = isCloud
            ? (decimal)(15 + Random.Shared.NextDouble() * 480)
            : (decimal)(800 + Random.Shared.NextDouble() * 12_000);

        return Product.Create(
            Guid.NewGuid(),
            $"{model} {region}-{sequence + 1}",
            supplier.Id,
            category.Id,
            isCloud ? "1 instancia / hora" : "1U rack",
            price,
            Random.Shared.Next(0, 250),
            sequence % 5,
            10,
            sequence % 17 == 0,
            DateTime.UtcNow);
    }
}
