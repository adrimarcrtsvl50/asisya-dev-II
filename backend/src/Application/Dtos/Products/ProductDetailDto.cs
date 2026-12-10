namespace Asisya.Application.Dtos;

public sealed record ProductDetailDto(
    Guid ProductId,
    string ProductName,
    Guid SupplierId,
    string SupplierName,
    Guid CategoryId,
    string CategoryName,
    string CategoryPicture,
    string QuantityPerUnit,
    decimal UnitPrice,
    int UnitsInStock,
    int UnitsOnOrder,
    int ReorderLevel,
    bool Discontinued,
    DateTime CreatedAt,
    string? CategoryDescription = null,
    string? CategoryPictureBase64 = null);
