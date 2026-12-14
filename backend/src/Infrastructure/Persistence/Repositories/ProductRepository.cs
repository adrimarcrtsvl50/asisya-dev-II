using System.Linq.Expressions;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class ProductRepository(AsisyaDbContext db) : IProductRepository
{
    private static readonly Expression<Func<Product, ProductReadModel>> ToReadModel = product => new ProductReadModel
    {
        Id = product.Id,
        ProductName = product.ProductName,
        SupplierId = product.SupplierId,
        SupplierName = product.Supplier.CompanyName,
        CategoryId = product.CategoryId,
        CategoryName = product.Category.Name,
        CategoryDescription = product.Category.Description,
        QuantityPerUnit = product.QuantityPerUnit,
        UnitPrice = product.UnitPrice,
        UnitsInStock = product.UnitsInStock,
        UnitsOnOrder = product.UnitsOnOrder,
        ReorderLevel = product.ReorderLevel,
        Discontinued = product.Discontinued,
        CreatedAt = product.CreatedAt,
        Version = product.Version
    };

    public async Task<(IReadOnlyList<ProductReadModel> Items, ProductCounts Counts)> SearchAsync(
        ProductQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var filtered = Filter(db.Products.AsNoTracking(), query);
        // Los tres totales salen de un único recorrido de las filas filtradas.
        var counts = await filtered
            .GroupBy(_ => 1)
            .Select(group => new ProductCounts(
                group.Count(),
                group.Count(product => product.Discontinued),
                group.Count(product => product.UnitsInStock <= product.ReorderLevel)))
            .FirstOrDefaultAsync(cancellationToken) ?? ProductCounts.None;
        var items = await ApplySort(filtered, query)
            .Skip(checked((int)query.Offset))
            .Take(query.PageSize)
            .Select(ToReadModel)
            .ToListAsync(cancellationToken);

        return (items, counts);
    }

    public Task<ProductReadModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking()
            .Where(product => product.Id == id)
            .Select(ToReadModel)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Product?> GetTrackedByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Products.AsTracking().FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task AddAsync(Product product, CancellationToken cancellationToken) =>
        await db.Products.AddAsync(product, cancellationToken);

    public void Remove(Product product) => db.Products.Remove(product);

    private static IQueryable<Product> Filter(IQueryable<Product> products, ProductQuery query)
    {
        if (!string.IsNullOrEmpty(query.Search))
        {
            // El texto del usuario se busca como literal. Cada columna tiene su índice de trigramas.
            var pattern = LikePattern.Contains(query.Search);
            products = products.Where(product =>
                EF.Functions.ILike(product.ProductName, pattern, LikePattern.EscapeCharacter) ||
                EF.Functions.ILike(product.QuantityPerUnit, pattern, LikePattern.EscapeCharacter));
        }

        if (query.CategoryId is { } categoryId)
        {
            products = products.Where(product => product.CategoryId == categoryId);
        }

        if (!string.IsNullOrEmpty(query.CategoryName))
        {
            var categoryName = LikePattern.Exact(query.CategoryName);
            products = products.Where(product => EF.Functions.ILike(product.Category.Name, categoryName, LikePattern.EscapeCharacter));
        }

        if (query.MinPrice is { } minPrice)
        {
            products = products.Where(product => product.UnitPrice >= minPrice);
        }

        if (query.MaxPrice is { } maxPrice)
        {
            products = products.Where(product => product.UnitPrice <= maxPrice);
        }

        if (query.MinStock is { } minStock)
        {
            products = products.Where(product => product.UnitsInStock >= minStock);
        }

        if (query.MaxStock is { } maxStock)
        {
            products = products.Where(product => product.UnitsInStock <= maxStock);
        }

        if (query.Discontinued is { } discontinued)
        {
            products = products.Where(product => product.Discontinued == discontinued);
        }

        return products;
    }

    /// <summary>
    /// Ordena por el campo pedido y desempata por id en la misma dirección. Sin desempate, dos filas con el
    /// mismo valor pueden cambiar de lugar entre consultas y una página repetiría u omitiría registros.
    /// </summary>
    private static IQueryable<Product> ApplySort(IQueryable<Product> products, ProductQuery query)
    {
        var descending = query.Descending;
        var ordered = query.ResolveSort() switch
        {
            ProductSortField.Price => descending
                ? products.OrderByDescending(product => product.UnitPrice)
                : products.OrderBy(product => product.UnitPrice),
            ProductSortField.Name => descending
                ? products.OrderByDescending(product => product.ProductName)
                : products.OrderBy(product => product.ProductName),
            ProductSortField.Stock => descending
                ? products.OrderByDescending(product => product.UnitsInStock)
                : products.OrderBy(product => product.UnitsInStock),
            _ => descending
                ? products.OrderByDescending(product => product.CreatedAt)
                : products.OrderBy(product => product.CreatedAt)
        };

        return descending
            ? ordered.ThenByDescending(product => product.Id)
            : ordered.ThenBy(product => product.Id);
    }
}
