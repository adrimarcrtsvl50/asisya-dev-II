using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Domain.Entities;
using Asisya.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class ProductRepository : IProductRepository
{
    private readonly AsisyaDbContext _db;

    public ProductRepository(AsisyaDbContext db)
    {
        _db = db;
    }

    public async Task<(IReadOnlyList<ProductReadModel> Items, int TotalCount)> SearchAsync(
        ProductQuery query,
        CancellationToken cancellationToken)
    {
        var products = Filter(_db.Products.AsNoTracking(), query);
        var total = await products.CountAsync(cancellationToken);
        var items = await ApplySort(products, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(product => new ProductReadModel
            {
                Id = product.Id,
                ProductName = product.ProductName,
                SupplierId = product.SupplierId,
                SupplierName = product.Supplier.CompanyName,
                CategoryId = product.CategoryId,
                CategoryName = product.Category.Name,
                QuantityPerUnit = product.QuantityPerUnit,
                UnitPrice = product.UnitPrice,
                UnitsInStock = product.UnitsInStock,
                UnitsOnOrder = product.UnitsOnOrder,
                ReorderLevel = product.ReorderLevel,
                Discontinued = product.Discontinued,
                CreatedAt = product.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<ProductReadModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Products.AsNoTracking()
            .Where(product => product.Id == id)
            .Select(product => new ProductReadModel
            {
                Id = product.Id,
                ProductName = product.ProductName,
                SupplierId = product.SupplierId,
                SupplierName = product.Supplier.CompanyName,
                CategoryId = product.CategoryId,
                CategoryName = product.Category.Name,
                CategoryDescription = product.Category.Description,
                CategoryPicture = product.Category.Picture,
                CategoryPictureContentType = product.Category.PictureContentType,
                QuantityPerUnit = product.QuantityPerUnit,
                UnitPrice = product.UnitPrice,
                UnitsInStock = product.UnitsInStock,
                UnitsOnOrder = product.UnitsOnOrder,
                ReorderLevel = product.ReorderLevel,
                Discontinued = product.Discontinued,
                CreatedAt = product.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Product?> GetTrackedByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Products.AsTracking().FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public Task AddAsync(Product product, CancellationToken cancellationToken) =>
        _db.Products.AddAsync(product, cancellationToken).AsTask();

    public void Remove(Product product) => _db.Products.Remove(product);

    public Task<int> BulkInsertAsync(IReadOnlyList<Product> products, CancellationToken cancellationToken) =>
        new ProductBulkSeeder().InsertAsync(_db, products, cancellationToken);

    private static IQueryable<Product> Filter(IQueryable<Product> products, ProductQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = $"%{query.Search}%";
            products = products.Where(product =>
                EF.Functions.ILike(product.ProductName, term) ||
                EF.Functions.ILike(product.QuantityPerUnit, term));
        }

        if (query.CategoryId is Guid categoryId)
        {
            products = products.Where(product => product.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(query.CategoryName))
        {
            products = products.Where(product => EF.Functions.ILike(product.Category.Name, query.CategoryName));
        }

        if (query.MinPrice is decimal minPrice)
        {
            products = products.Where(product => product.UnitPrice >= minPrice);
        }

        if (query.MaxPrice is decimal maxPrice)
        {
            products = products.Where(product => product.UnitPrice <= maxPrice);
        }

        if (query.MinStock is int minStock)
        {
            products = products.Where(product => product.UnitsInStock >= minStock);
        }

        if (query.MaxStock is int maxStock)
        {
            products = products.Where(product => product.UnitsInStock <= maxStock);
        }

        if (query.Discontinued is bool discontinued)
        {
            products = products.Where(product => product.Discontinued == discontinued);
        }

        return products;
    }

    private static IQueryable<Product> ApplySort(IQueryable<Product> products, ProductQuery query)
    {
        var descending = query.Descending;
        return query.SortBy.ToLowerInvariant() switch
        {
            "price" or "unitprice" => descending
                ? products.OrderByDescending(product => product.UnitPrice)
                : products.OrderBy(product => product.UnitPrice),
            "name" or "productname" => descending
                ? products.OrderByDescending(product => product.ProductName)
                : products.OrderBy(product => product.ProductName),
            "stock" or "unitsinstock" => descending
                ? products.OrderByDescending(product => product.UnitsInStock)
                : products.OrderBy(product => product.UnitsInStock),
            _ => descending
                ? products.OrderByDescending(product => product.CreatedAt)
                : products.OrderBy(product => product.CreatedAt)
        };
    }
}
