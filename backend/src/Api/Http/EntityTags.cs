using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Primitives;

namespace Asisya.Api.Http;

/// <summary>Utilidades para las cabeceras <c>ETag</c>, <c>If-None-Match</c> e <c>If-Match</c>.</summary>
public static class EntityTags
{
    private const string Wildcard = "*";

    public static string ForVersion(uint version) =>
        string.Create(CultureInfo.InvariantCulture, $"\"{version}\"");

    public static string ForContent(ReadOnlySpan<byte> content) =>
        $"\"{Convert.ToHexStringLower(SHA256.HashData(content).AsSpan(0, 16))}\"";

    /// <summary>Indica si alguna de las etiquetas de la cabecera coincide con la actual (comparación débil).</summary>
    public static bool Matches(StringValues header, string current)
    {
        var currentValue = Unquote(current);
        foreach (var tag in Split(header))
        {
            if (tag == Wildcard || string.Equals(Unquote(tag), currentValue, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Versiones que acepta una cabecera <c>If-Match</c>. Devuelve <c>null</c> si la cabecera falta o es <c>*</c>
    /// (no se exige una versión concreta) y una lista vacía si no trae ninguna versión reconocible.
    /// </summary>
    public static IReadOnlyCollection<uint>? ParseVersions(StringValues header)
    {
        if (StringValues.IsNullOrEmpty(header))
        {
            return null;
        }

        var versions = new List<uint>();
        foreach (var tag in Split(header))
        {
            if (tag == Wildcard)
            {
                return null;
            }

            if (uint.TryParse(Unquote(tag), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            {
                versions.Add(version);
            }
        }

        return versions;
    }

    private static IEnumerable<string> Split(StringValues header)
    {
        foreach (var value in header)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            foreach (var tag in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                yield return tag;
            }
        }
    }

    /// <summary>Quita el prefijo de etiqueta débil y las comillas: <c>W/"12"</c> pasa a <c>12</c>.</summary>
    private static string Unquote(string tag)
    {
        var value = tag.StartsWith("W/", StringComparison.OrdinalIgnoreCase) ? tag[2..] : tag;
        return value.Trim().Trim('"');
    }
}
