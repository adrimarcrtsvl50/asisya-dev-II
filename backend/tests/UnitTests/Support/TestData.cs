using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using Asisya.Domain.Security;

namespace Asisya.UnitTests.Support;

internal static class TestData
{
    public static readonly DateTime Now = new(2026, 12, 9, 15, 0, 0, DateTimeKind.Utc);

    /// <summary>Cabecera PNG válida seguida de relleno.</summary>
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01, 0x02];

    public static CategorySummary Summary(string name = "SERVIDORES") =>
        new(Guid.NewGuid(), name, "Descripción", "image/svg+xml", true, Now);

    public static Category Category(string name = "SERVIDORES")
    {
        var picture = CategoryPictures.DefaultFor(name);
        return Asisya.Domain.Entities.Category.Create(Guid.NewGuid(), name, "Descripción", picture.Content, picture.ContentType, Now);
    }

    public static Supplier Supplier(string name = "Andes Rack") =>
        Asisya.Domain.Entities.Supplier.Create(Guid.NewGuid(), name, "Laura Méndez", "Bogotá", "Colombia");

    public static ProductData Data(Guid? categoryId = null, Guid? supplierId = null, string name = "ProLiant DL380") => new()
    {
        ProductName = name,
        SupplierId = supplierId ?? Guid.NewGuid(),
        CategoryId = categoryId ?? Guid.NewGuid(),
        QuantityPerUnit = "1U rack",
        UnitPrice = 3450m,
        UnitsInStock = 25,
        UnitsOnOrder = 2,
        ReorderLevel = 5
    };

    public static Product Product(Guid? categoryId = null, Guid? supplierId = null, string name = "ProLiant DL380") =>
        Asisya.Domain.Entities.Product.Create(Guid.NewGuid(), Data(categoryId, supplierId, name), Now);

    public static UserAccount User(string username = "admin", string role = Roles.Admin) =>
        UserAccount.Create(Guid.NewGuid(), username, "hash", role, Now);

    public static ProductReadModel ReadModel(Guid? id = null, Guid? categoryId = null, uint version = 7) => new()
    {
        Id = id ?? Guid.NewGuid(),
        ProductName = "ProLiant DL380",
        SupplierId = Guid.NewGuid(),
        SupplierName = "Andes Rack",
        CategoryId = categoryId ?? Guid.NewGuid(),
        CategoryName = "SERVIDORES",
        CategoryDescription = "Servidores rack y torre",
        QuantityPerUnit = "1U rack",
        UnitPrice = 3450m,
        UnitsInStock = 25,
        UnitsOnOrder = 2,
        ReorderLevel = 5,
        Discontinued = false,
        CreatedAt = Now,
        Version = version
    };

    public static CreateProductRequestDto CreateRequest(Guid? categoryId = null, Guid? supplierId = null) => new()
    {
        ProductName = "Rack de borde",
        SupplierId = supplierId ?? Guid.NewGuid(),
        CategoryId = categoryId ?? Guid.NewGuid(),
        QuantityPerUnit = "1 nodo",
        UnitPrice = 1500m,
        UnitsInStock = 4,
        UnitsOnOrder = 1,
        ReorderLevel = 2,
        Discontinued = false
    };

    public static UpdateProductRequestDto UpdateRequest(Guid? categoryId = null, Guid? supplierId = null) => new()
    {
        ProductName = "Rack de borde editado",
        SupplierId = supplierId ?? Guid.NewGuid(),
        CategoryId = categoryId ?? Guid.NewGuid(),
        QuantityPerUnit = "2 nodos",
        UnitPrice = 1800m,
        UnitsInStock = 6,
        UnitsOnOrder = 0,
        ReorderLevel = 3,
        Discontinued = true
    };
}

/// <summary>Caché de prueba: siempre ejecuta la fábrica y anota qué se pidió y qué se invalidó.</summary>
internal sealed class RecordingCache : ICatalogCache
{
    public List<string> Requests { get; } = [];

    public List<string> Invalidations { get; } = [];

    public Task<T> GetOrCreateAsync<T>(
        string region,
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
        where T : class
    {
        Requests.Add($"{region}:{key}");
        return factory(cancellationToken);
    }

    public Task InvalidateAsync(string region, CancellationToken cancellationToken)
    {
        Invalidations.Add(region);
        return Task.CompletedTask;
    }

    public Task<bool> ProbeAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}
