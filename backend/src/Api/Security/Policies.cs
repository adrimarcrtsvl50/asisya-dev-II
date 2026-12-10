namespace Asisya.Api.Security;

/// <summary>Políticas de autorización del catálogo. Cada una se concede a un conjunto de roles.</summary>
public static class Policies
{
    /// <summary>Consultar: cualquier cuenta autenticada.</summary>
    public const string CatalogRead = "catalog.read";

    /// <summary>Crear, modificar y borrar: Admin y Editor.</summary>
    public const string CatalogWrite = "catalog.write";

    /// <summary>Cargas masivas: Admin y Service (procesos internos).</summary>
    public const string CatalogBulk = "catalog.bulk";
}

public static class RateLimitPolicies
{
    public const string Login = "login";

    public const string Bulk = "bulk";
}

public static class MediaTypes
{
    /// <summary>Tipo de contenido de todas las respuestas de error (RFC 9457).</summary>
    public const string ProblemJson = "application/problem+json";
}
