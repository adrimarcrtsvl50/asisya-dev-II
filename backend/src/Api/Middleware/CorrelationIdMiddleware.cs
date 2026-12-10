using Microsoft.Extensions.Primitives;

namespace Asisya.Api.Middleware;

/// <summary>
/// Asigna a cada solicitud un identificador de correlación: usa el que envía el cliente en
/// <c>X-Correlation-Id</c> o genera uno. Lo devuelve en la respuesta y lo añade a los logs.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    public const string ItemKey = "CorrelationId";

    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var correlationId = Resolve(context.Request.Headers[HeaderName]);
        context.Items[ItemKey] = correlationId;

        // Se escribe al empezar la respuesta para que sobreviva aunque el manejador de errores la reinicie.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { [ItemKey] = correlationId }))
        {
            await next(context);
        }
    }

    private static string Resolve(StringValues header)
    {
        var candidate = header.ToString();
        return IsSafe(candidate) ? candidate : Guid.NewGuid().ToString("N");
    }

    private static bool IsSafe(string value) =>
        value.Length is > 0 and <= MaxLength
        && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
}
