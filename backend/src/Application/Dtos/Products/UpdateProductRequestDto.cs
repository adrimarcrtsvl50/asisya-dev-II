namespace Asisya.Application.Dtos;

public sealed record UpdateProductRequestDto
{
    public string ProductName { get; init; } = string.Empty;

    public Guid SupplierId { get; init; }

    public Guid CategoryId { get; init; }

    public string? QuantityPerUnit { get; init; }

    public decimal UnitPrice { get; init; }

    public int UnitsInStock { get; init; }

    public int UnitsOnOrder { get; init; }

    public int ReorderLevel { get; init; }

    public bool Discontinued { get; init; }
}
