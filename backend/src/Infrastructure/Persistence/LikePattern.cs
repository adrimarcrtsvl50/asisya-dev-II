namespace Asisya.Infrastructure.Persistence;

/// <summary>
/// Construye patrones para <c>LIKE</c>/<c>ILIKE</c> tratando el texto del usuario como literal:
/// <c>%</c>, <c>_</c> y la barra invertida se escapan con <see cref="EscapeCharacter"/>.
/// </summary>
public static class LikePattern
{
    /// <summary>
    /// Carácter de escape de los patrones. Hay que pasarlo siempre a <c>EF.Functions.ILike</c>: sin él,
    /// el proveedor genera <c>ESCAPE ''</c>, que desactiva el escape y deja la barra como texto.
    /// </summary>
    public const string EscapeCharacter = "\\";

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
