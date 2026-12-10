using System.Text;
using Microsoft.Net.Http.Headers;

namespace Asisya.Api.Middleware;

/// <summary>
/// La API solo lee cuerpos en UTF-8. Una cabecera <c>Content-Type</c> ilegible, o que declara otro juego de
/// caracteres, se rechaza aquí con 415: más adelante, el intento de leer el cuerpo acabaría en un error interno.
/// </summary>
public sealed class RequestContentTypeMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (IsAcceptable(context.Request.ContentType))
        {
            return next(context);
        }

        // Sin cuerpo: el formato común de los errores lo añade la canalización al ver el código de estado.
        context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Admite la ausencia de cabecera y cualquier tipo bien formado cuyo juego de caracteres, si lo declara,
    /// sea UTF-8. Qué tipos se aceptan después (solo <c>application/json</c>) lo decide cada operación.
    /// </summary>
    public static bool IsAcceptable(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return true;
        }

        try
        {
            if (!MediaTypeHeaderValue.TryParse(contentType, out var mediaType))
            {
                return false;
            }

            if (mediaType.Parameters.Any(parameter => !parameter.Value.HasValue || parameter.Value.Length == 0))
            {
                return false;
            }

            if (!mediaType.Charset.HasValue)
            {
                return true;
            }

            // El nombre puede venir entre comillas y en cualquier combinación de mayúsculas: se resuelve antes de comparar.
            var charset = HeaderUtilities.RemoveQuotes(mediaType.Charset).ToString();
            return Encoding.GetEncoding(charset).CodePage == Encoding.UTF8.CodePage;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            return false;
        }
    }
}
