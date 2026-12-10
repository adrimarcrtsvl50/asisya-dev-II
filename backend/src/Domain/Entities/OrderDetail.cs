namespace Asisya.Domain.Entities;

public sealed class OrderDetail
{
    public Guid OrderId { get; init; }

    public Order Order { get; init; } = null!;

    public Guid ProductId { get; init; }

    public Product Product { get; init; } = null!;

    public decimal UnitPrice { get; init; }

    public short Quantity { get; init; }

    public decimal Discount { get; init; }
}
