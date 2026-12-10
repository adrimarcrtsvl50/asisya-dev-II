namespace Asisya.Domain.Entities;

public sealed class Shipper
{
    public Guid ShipperId { get; init; }

    public string CompanyName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public ICollection<Order> Orders { get; } = new List<Order>();
}
