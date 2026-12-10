using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;

namespace Asisya.Application.Mapping;

public static class SupplierMapper
{
    public static SupplierResponse ToResponse(Supplier supplier) =>
        new(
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

public static class ProductMapper
{
    public static ProductListItemDto ToResponse(ProductReadModel product) =>
        new(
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

    public static ProductDetailDto ToDetail(ProductReadModel product) =>
        new(
            product.Id,
            product.ProductName,
            product.SupplierId,
            product.SupplierName,
            product.CategoryId,
            product.CategoryName,
            CategoryPictures.ToDataUri(product.CategoryPicture, product.CategoryPictureContentType),
            product.QuantityPerUnit,
            product.UnitPrice,
            product.UnitsInStock,
            product.UnitsOnOrder,
            product.ReorderLevel,
            product.Discontinued,
            product.CreatedAt,
            product.CategoryDescription,
            product.CategoryPicture is { Length: > 0 } picture
                ? Convert.ToBase64String(picture)
                : null);
}
