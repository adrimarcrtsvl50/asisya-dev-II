namespace Asisya.Application.Catalog;

/// <summary>Totales de todos los productos que cumplen los filtros de una consulta, no solo de la página.</summary>
/// <param name="LowStock">Productos con existencias iguales o menores a su punto de reorden.</param>
public sealed record ProductCounts(int Total, int Discontinued, int LowStock)
{
    public static readonly ProductCounts None = new(0, 0, 0);
}
