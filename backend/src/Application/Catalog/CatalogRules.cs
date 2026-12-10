namespace Asisya.Application.Catalog;

public static class CatalogRules
{
    /// <summary>Máximo de productos aleatorios por solicitud de carga.</summary>
    public const int MaxBulkQuantity = 100_000;

    /// <summary>Máximo de productos explícitos por lote (acota el tamaño del cuerpo de la solicitud).</summary>
    public const int MaxBatchItems = 5_000;

    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    public const int MaxSearchLength = 100;

    /// <summary>
    /// Letras o números seguidos que debe traer una búsqueda. Es lo mínimo que un índice de trigramas
    /// puede aprovechar: con menos, la consulta tendría que recorrer toda la tabla.
    /// </summary>
    public const int MinSearchRun = 3;

    public const int MaxBulkCategories = 20;

    public const int MaxPictureBytes = 150 * 1024;

    public const string CopyStrategy = "postgresql-binary-copy";

    public const string DefaultQuantityPerUnit = "1 unidad";

    /// <summary>Categorías que usa la carga aleatoria cuando la solicitud no indica otras.</summary>
    public static IReadOnlyList<string> DefaultBulkCategories { get; } = ["SERVIDORES", "CLOUD"];
}
