using System.Globalization;
using Asisya.Application.Catalog;

namespace Asisya.Application.Common;

public enum ProductSortField
{
    CreatedAt,
    Name,
    Price,
    Stock
}

/// <summary>Parámetros de <c>GET /Products</c>: paginación, filtros, búsqueda y orden.</summary>
public sealed class ProductQuery
{
    public const string DefaultSort = "createdAt";

    private static readonly Dictionary<string, ProductSortField> SortFields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["createdAt"] = ProductSortField.CreatedAt,
        ["name"] = ProductSortField.Name,
        ["productName"] = ProductSortField.Name,
        ["price"] = ProductSortField.Price,
        ["unitPrice"] = ProductSortField.Price,
        ["stock"] = ProductSortField.Stock,
        ["unitsInStock"] = ProductSortField.Stock
    };

    /// <summary>Número de página, desde 1.</summary>
    public int Page { get; set; } = 1;

    /// <summary>Registros por página, entre 1 y 100.</summary>
    public int PageSize { get; set; } = CatalogRules.DefaultPageSize;

    /// <summary>
    /// Texto a buscar en el nombre o en la cantidad por unidad, sin distinguir mayúsculas.
    /// Debe incluir al menos 3 letras o números seguidos.
    /// </summary>
    public string? Search { get; set; }

    public Guid? CategoryId { get; set; }

    /// <summary>Nombre exacto de la categoría, sin distinguir mayúsculas.</summary>
    public string? CategoryName { get; set; }

    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    public int? MinStock { get; set; }

    public int? MaxStock { get; set; }

    public bool? Discontinued { get; set; }

    /// <summary>Campo de orden: createdAt, name, price o stock.</summary>
    public string SortBy { get; set; } = DefaultSort;

    public bool Descending { get; set; } = true;

    /// <summary>Registros que quedan antes de la página pedida. Se calcula en 64 bits para que no desborde.</summary>
    public long Offset => (long)(Page - 1) * PageSize;

    /// <summary>Indica si la página se puede pedir a la base: su desplazamiento cabe en un entero de 32 bits.</summary>
    public bool HasAddressableOffset => Offset <= int.MaxValue;

    /// <summary>Las páginas con texto libre no se guardan en caché: sus claves no tienen límite.</summary>
    public bool IsCacheable => string.IsNullOrEmpty(Search);

    public static bool IsKnownSort(string? sortBy) => sortBy is not null && SortFields.ContainsKey(sortBy.Trim());

    /// <summary>
    /// Indica si el texto se puede buscar con el índice: necesita al menos
    /// <see cref="CatalogRules.MinSearchRun"/> letras o números seguidos.
    /// </summary>
    public static bool IsSearchable(string? search)
    {
        var run = 0;
        foreach (var character in search ?? string.Empty)
        {
            run = char.IsLetterOrDigit(character) ? run + 1 : 0;
            if (run >= CatalogRules.MinSearchRun)
            {
                return true;
            }
        }

        return false;
    }

    public ProductSortField ResolveSort() =>
        SortFields.TryGetValue(SortBy.Trim(), out var field) ? field : ProductSortField.CreatedAt;

    public ProductQuery Normalize()
    {
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        CategoryName = string.IsNullOrWhiteSpace(CategoryName) ? null : CategoryName.Trim();
        SortBy = string.IsNullOrWhiteSpace(SortBy) ? DefaultSort : SortBy.Trim();
        return this;
    }

    public string CacheKey() => string.Join(
        '|',
        Page.ToString(CultureInfo.InvariantCulture),
        PageSize.ToString(CultureInfo.InvariantCulture),
        CategoryId?.ToString("N"),
        CategoryName?.ToUpperInvariant(),
        MinPrice?.ToString(CultureInfo.InvariantCulture),
        MaxPrice?.ToString(CultureInfo.InvariantCulture),
        MinStock?.ToString(CultureInfo.InvariantCulture),
        MaxStock?.ToString(CultureInfo.InvariantCulture),
        Discontinued?.ToString(),
        ResolveSort().ToString(),
        Descending.ToString());
}
