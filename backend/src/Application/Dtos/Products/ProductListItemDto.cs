namespace Asisya.Application.Dtos;

public sealed record ProductListItemDto(
    Guid ProductId,
    string ProductName,
    Guid SupplierId,
    string SupplierName,
    Guid CategoryId,
    string CategoryName,
    string QuantityPerUnit,
    decimal UnitPrice,
    int UnitsInStock,
    int UnitsOnOrder,
    int ReorderLevel,
    bool Discontinued,
    DateTime CreatedAt);
