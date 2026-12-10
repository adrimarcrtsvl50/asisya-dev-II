namespace Asisya.Application.Dtos;

public sealed class ProductIntakeRequest
{
    public int? Count { get; init; }

    public int? Quantity { get; init; }

    public int? BulkCount { get; init; }

    public int? GenerateRandomCount { get; init; }

    public List<string>? Categories { get; init; }

    public List<string>? TargetCategoryNames { get; init; }

    public string? Mode { get; init; }

    public List<CreateProductRequestDto>? Items { get; init; }

    public CreateProductRequestDto? Product { get; init; }

    public string? ProductName { get; init; }

    public Guid SupplierId { get; init; }

    public Guid CategoryId { get; init; }

    public string? QuantityPerUnit { get; init; }

    public decimal UnitPrice { get; init; }

    public int UnitsInStock { get; init; }

    public int UnitsOnOrder { get; init; }

    public int ReorderLevel { get; init; }

    public bool Discontinued { get; init; }

    public bool IsRandomBulk =>
        Count is not null || Quantity is not null || BulkCount is not null || GenerateRandomCount is not null;

    public bool IsItemBatch => !IsRandomBulk && Items is { Count: > 0 };

    public BulkGenerateProductsRequestDto ToBulk() => new()
    {
        Count = Count,
        Quantity = Quantity,
        BulkCount = BulkCount,
        GenerateRandomCount = GenerateRandomCount,
        CategoryNames = RequestedCategories,
        Mode = string.IsNullOrWhiteSpace(Mode) ? "sync" : Mode
    };

    public CreateProductRequestDto ToCreate() => Product ?? new()
    {
        ProductName = ProductName ?? string.Empty,
        SupplierId = SupplierId,
        CategoryId = CategoryId,
        QuantityPerUnit = QuantityPerUnit,
        UnitPrice = UnitPrice,
        UnitsInStock = UnitsInStock,
        UnitsOnOrder = UnitsOnOrder,
        ReorderLevel = ReorderLevel,
        Discontinued = Discontinued
    };

    private IReadOnlyList<string>? RequestedCategories =>
        TargetCategoryNames is { Count: > 0 } ? TargetCategoryNames : Categories;
}
