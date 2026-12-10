namespace Asisya.Application.Catalog;

public sealed class ProductReadModel
{
    public Guid Id { get; init; }

    public string ProductName { get; init; } = string.Empty;

    public Guid SupplierId { get; init; }

    public string SupplierName { get; init; } = string.Empty;

    public Guid CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public string? CategoryDescription { get; init; }

    public byte[]? CategoryPicture { get; init; }

    public string? CategoryPictureContentType { get; init; }

    public string QuantityPerUnit { get; init; } = string.Empty;

    public decimal UnitPrice { get; init; }

    public int UnitsInStock { get; init; }

    public int UnitsOnOrder { get; init; }

    public int ReorderLevel { get; init; }

    public bool Discontinued { get; init; }

    public DateTime CreatedAt { get; init; }
}
