namespace Asisya.Application.Dtos;

public sealed record SupplierResponse(
    Guid Id,
    string CompanyName,
    string ContactName,
    string City,
    string Country,
    string? ContactTitle = null,
    string? Address = null,
    string? Region = null,
    string? PostalCode = null,
    string? Phone = null,
    string? Fax = null,
    string? HomePage = null);
