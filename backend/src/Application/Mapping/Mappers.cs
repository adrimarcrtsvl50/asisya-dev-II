using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;

namespace Asisya.Application.Mapping;

public static class CategoryMapper
{
    public static CategoryDto ToDto(CategorySummary category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return new CategoryDto(
            category.Id,
            category.Name,
            category.Description,
            category.HasPicture,
            category.PictureContentType,
            CategoryPictures.UrlFor(category.Id),
            category.CreatedAt);
    }

    public static CategoryDto ToDto(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        return new CategoryDto(
            category.Id,
            category.Name,
            category.Description,
            category.Picture.Length > 0,
            category.PictureContentType,
            CategoryPictures.UrlFor(category.Id),
            category.CreatedAt);
    }
}

public static class ProductMapper
{
    public static ProductListItemDto ToListItem(ProductReadModel product)
    {
        ArgumentNullException.ThrowIfNull(product);

        return new ProductListItemDto(
            product.Id,
            product.ProductName,
            product.SupplierId,
            product.SupplierName,
            product.CategoryId,
            product.CategoryName,
            product.QuantityPerUnit,
            product.UnitPrice,
            product.UnitsInStock,
            product.UnitsOnOrder,
            product.ReorderLevel,
            product.Discontinued,
            product.CreatedAt);
    }

    public static ProductDetailDto ToDetail(ProductReadModel product, CategoryPicture? picture)
    {
        ArgumentNullException.ThrowIfNull(product);

        return new ProductDetailDto(
            product.Id,
            product.ProductName,
            product.SupplierId,
            product.SupplierName,
            product.CategoryId,
            product.CategoryName,
            product.CategoryDescription,
            CategoryPictures.ToDataUri(picture),
            CategoryPictures.UrlFor(product.CategoryId),
            product.QuantityPerUnit,
            product.UnitPrice,
            product.UnitsInStock,
            product.UnitsOnOrder,
            product.ReorderLevel,
            product.Discontinued,
            product.CreatedAt,
            product.Version);
    }

    public static Product ToEntity(ProductWriteRequestDto request, Guid id, DateTime createdAt) =>
        Product.Create(id, ToData(request), createdAt);

    public static ProductData ToData(ProductWriteRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new ProductData
        {
            ProductName = request.ProductName,
            SupplierId = request.SupplierId,
            CategoryId = request.CategoryId,
            QuantityPerUnit = QuantityPerUnitOrDefault(request.QuantityPerUnit),
            UnitPrice = request.UnitPrice,
            UnitsInStock = request.UnitsInStock,
            UnitsOnOrder = request.UnitsOnOrder,
            ReorderLevel = request.ReorderLevel,
            Discontinued = request.Discontinued
        };
    }

    public static string QuantityPerUnitOrDefault(string? quantityPerUnit) =>
        string.IsNullOrWhiteSpace(quantityPerUnit) ? CatalogRules.DefaultQuantityPerUnit : quantityPerUnit;
}

public static class SupplierMapper
{
    public static SupplierDto ToDto(Supplier supplier)
    {
        ArgumentNullException.ThrowIfNull(supplier);

        return new SupplierDto(
            supplier.Id,
            supplier.CompanyName,
            supplier.ContactName,
            supplier.City,
            supplier.Country,
            supplier.ContactTitle,
            supplier.Address,
            supplier.Region,
            supplier.PostalCode,
            supplier.Phone,
            supplier.Fax,
            supplier.HomePage);
    }
}

public static class BulkJobMapper
{
    public static BulkJobDto ToDto(BulkJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        // «Cargado» es un paso interno: para el cliente el trabajo sigue en curso hasta que se cierra.
        var status = job.Status == BulkJobStatus.Loaded ? BulkJobStatus.Running : job.Status;

        return new BulkJobDto(
            job.Id,
            status.ToString(),
            job.RequestedCount,
            job.InsertedCount,
            job.ElapsedMilliseconds,
            job.Error,
            job.CategoryNames,
            job.Attempts,
            job.RequestedBy,
            job.CreatedAt,
            job.StartedAt,
            job.FinishedAt);
    }
}
