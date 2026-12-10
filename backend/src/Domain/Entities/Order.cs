namespace Asisya.Domain.Entities;

public sealed class Order
{
    public Guid OrderId { get; init; }

    public Guid? CustomerId { get; init; }

    public Customer? Customer { get; init; }

    public Guid? EmployeeId { get; init; }

    public Employee? Employee { get; init; }

    public DateTime? OrderDate { get; init; }

    public DateTime? RequiredDate { get; init; }

    public DateTime? ShippedDate { get; init; }

    public Guid? ShipVia { get; init; }

    public Shipper? Shipper { get; init; }

    public decimal Freight { get; init; }

    public string? ShipName { get; init; }

    public string? ShipAddress { get; init; }

    public string? ShipCity { get; init; }

    public string? ShipRegion { get; init; }

    public string? ShipPostalCode { get; init; }

    public string? ShipCountry { get; init; }

    public ICollection<OrderDetail> OrderDetails { get; } = new List<OrderDetail>();
}
