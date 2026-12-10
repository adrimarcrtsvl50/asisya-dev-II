namespace Asisya.Infrastructure.Persistence;

/// <summary>
/// Construye patrones para <c>LIKE</c>/<c>ILIKE</c> tratando el texto del usuario como literal:
/// <c>%</c>, <c>_</c> y la barra invertida se escapan (la barra es el carácter de escape por defecto en PostgreSQL).
/// </summary>
public static class LikePattern
{
    public static string Escape(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }

    /// <summary>Patrón «contiene».</summary>
    public static string Contains(string value) => $"%{Escape(value)}%";

    /// <summary>Patrón de igualdad (útil con <c>ILIKE</c> para comparar sin distinguir mayúsculas).</summary>
    public static string Exact(string value) => Escape(value);
}
