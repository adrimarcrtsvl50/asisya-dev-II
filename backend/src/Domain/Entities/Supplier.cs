using Asisya.Domain.Exceptions;

namespace Asisya.Domain.Entities;

public sealed class Supplier
{
    private Supplier()
    {
    }

    public Guid Id { get; private set; }

    public string CompanyName { get; private set; } = string.Empty;

    public string ContactName { get; private set; } = string.Empty;

    public string? ContactTitle { get; private set; }

    public string? Address { get; private set; }

    public string City { get; private set; } = string.Empty;

    public string? Region { get; private set; }

    public string? PostalCode { get; private set; }

    public string Country { get; private set; } = string.Empty;

    public string? Phone { get; private set; }

    public string? Fax { get; private set; }

    public string? HomePage { get; private set; }

    public ICollection<Product> Products { get; } = new List<Product>();

    public static Supplier Create(
        Guid id,
        string companyName,
        string contactName,
        string city,
        string country,
        string? contactTitle = null,
        string? address = null,
        string? region = null,
        string? postalCode = null,
        string? phone = null,
        string? fax = null,
        string? homePage = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El identificador del proveedor es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(companyName))
        {
            throw new DomainException("El nombre del proveedor es obligatorio.");
        }

        return new Supplier
        {
            Id = id,
            CompanyName = companyName.Trim(),
            ContactName = contactName?.Trim() ?? string.Empty,
            City = city?.Trim() ?? string.Empty,
            Country = country?.Trim() ?? string.Empty,
            ContactTitle = contactTitle,
            Address = address,
            Region = region,
            PostalCode = postalCode,
            Phone = phone,
            Fax = fax,
            HomePage = homePage
        };
    }
}
