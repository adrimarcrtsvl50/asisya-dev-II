namespace Asisya.Domain.Entities;

/// <summary>Datos editables de un producto: los mismos al crearlo y al actualizarlo.</summary>
public sealed record ProductData
{
    public required string ProductName { get; init; }

    public required Guid SupplierId { get; init; }

    public required Guid CategoryId { get; init; }

    public required string QuantityPerUnit { get; init; }

    public decimal UnitPrice { get; init; }

    public int UnitsInStock { get; init; }

    public int UnitsOnOrder { get; init; }

    public int ReorderLevel { get; init; }

    public bool Discontinued { get; init; }
}
