namespace Asisya.Application.Dtos;

public sealed record ProductListItemDto(
    Guid ProductId,
    string ProductName,
    Guid SupplierId,
    string SupplierName,
    Guid CategoryId,
    string CategoryName,
    string QuantityPerUnit,
    decimal UnitPrice,
    int UnitsInStock,
    int UnitsOnOrder,
    int ReorderLevel,
    bool Discontinued,
    DateTime CreatedAt);

/// <param name="CategoryPicture">Foto de la categoría como data URI, lista para un <c>&lt;img&gt;</c>.</param>
/// <param name="CategoryPictureUrl">Ruta del recurso binario de la misma foto.</param>
/// <param name="Version">Versión de la fila. Es el valor del <c>ETag</c> y sirve para <c>If-Match</c>.</param>
public sealed record ProductDetailDto(
    Guid ProductId,
    string ProductName,
    Guid SupplierId,
    string SupplierName,
    Guid CategoryId,
    string CategoryName,
    string? CategoryDescription,
    string CategoryPicture,
    string CategoryPictureUrl,
    string QuantityPerUnit,
    decimal UnitPrice,
    int UnitsInStock,
    int UnitsOnOrder,
    int ReorderLevel,
    bool Discontinued,
    DateTime CreatedAt,
    uint Version);

/// <summary>Campos que se pueden escribir en un producto. Los comparten el alta y la actualización.</summary>
public abstract record ProductWriteRequestDto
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

public sealed record CreateProductRequestDto : ProductWriteRequestDto;

public sealed record UpdateProductRequestDto : ProductWriteRequestDto;

public sealed class PagedResultDto<T>
{
    public required IReadOnlyList<T> Items { get; init; }

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>Registros descontinuados entre todos los que cumplen los filtros, no solo los de esta página.</summary>
    public int? DiscontinuedCount { get; init; }

    public int? ActiveCount => DiscontinuedCount is { } discontinued ? TotalCount - discontinued : null;

    /// <summary>Registros filtrados con existencias iguales o menores a su punto de reorden.</summary>
    public int? LowStockCount { get; init; }
}
