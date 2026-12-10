namespace Asisya.Application.Dtos;

public sealed record SupplierDto(
    Guid Id,
    string CompanyName,
    string ContactName,
    string City,
    string Country,
    string? ContactTitle,
    string? Address,
    string? Region,
    string? PostalCode,
    string? Phone,
    string? Fax,
    string? HomePage);
