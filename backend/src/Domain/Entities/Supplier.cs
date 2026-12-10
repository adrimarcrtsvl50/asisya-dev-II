namespace Asisya.Domain.Entities;

public sealed class Supplier
{
    public Guid Id { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public string ContactName { get; set; } = string.Empty;

    public string? ContactTitle { get; set; }

    public string? Address { get; set; }

    public string City { get; set; } = string.Empty;

    public string? Region { get; set; }

    public string? PostalCode { get; set; }

    public string Country { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Fax { get; set; }

    public string? HomePage { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
