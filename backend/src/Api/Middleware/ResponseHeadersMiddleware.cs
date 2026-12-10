using Asisya.Api.Options;
using Microsoft.Extensions.Options;

namespace Asisya.Api.Middleware;

/// <summary>Cabeceras de seguridad comunes y, si se activa, la réplica que atendió la solicitud.</summary>
public sealed class ResponseHeadersMiddleware(RequestDelegate next, IOptions<DiagnosticsSettings> diagnostics)
{
    public const string InstanceHeader = "X-Instance-Id";

    private const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    private readonly string? _instanceId = diagnostics.Value.InstanceHeader ? Environment.MachineName : null;

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var isSwagger = context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";

            // La interfaz de Swagger necesita cargar sus scripts y estilos; el resto de la API no sirve HTML.
            if (!isSwagger && !headers.ContainsKey("Content-Security-Policy"))
            {
                headers.ContentSecurityPolicy = ApiContentSecurityPolicy;
            }

            if (_instanceId is not null)
            {
                headers[InstanceHeader] = _instanceId;
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
