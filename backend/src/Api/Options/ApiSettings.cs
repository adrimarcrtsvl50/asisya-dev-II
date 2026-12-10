namespace Asisya.Api.Options;

public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    /// <summary>Intentos de inicio de sesión por dirección IP.</summary>
    public RateLimitWindow Login { get; set; } = new() { PermitLimit = 10, WindowSeconds = 60 };

    /// <summary>Cargas masivas por usuario.</summary>
    public RateLimitWindow Bulk { get; set; } = new() { PermitLimit = 10, WindowSeconds = 60 };
}

public sealed class RateLimitWindow
{
    public int PermitLimit { get; set; } = 10;

    public int WindowSeconds { get; set; } = 60;
}

public sealed class SwaggerSettings
{
    public const string SectionName = "Swagger";

    /// <summary>Fuera de desarrollo, Swagger solo se publica si se activa de forma explícita.</summary>
    public bool Enabled { get; set; }
}

public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    public const string PolicyName = "frontend";

    public IList<string> Origins { get; } = [];
}

public sealed class ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>Activar solo cuando la API está detrás de un proxy o balanceador de confianza.</summary>
    public bool Enabled { get; set; }

    /// <summary>Número de proxies por delante de la API.</summary>
    public int ForwardLimit { get; set; } = 1;

    /// <summary>Redes (CIDR) desde las que se aceptan las cabeceras X-Forwarded-*.</summary>
    public IList<string> KnownNetworks { get; } = [];
}

public sealed class DiagnosticsSettings
{
    public const string SectionName = "Diagnostics";

    /// <summary>Añade la cabecera X-Instance-Id para ver qué réplica atendió cada solicitud.</summary>
    public bool InstanceHeader { get; set; }
}
