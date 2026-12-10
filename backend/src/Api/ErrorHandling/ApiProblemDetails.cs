using System.Diagnostics;
using Asisya.Api.Middleware;

namespace Asisya.Api.ErrorHandling;

/// <summary>
/// Da a todas las respuestas de error la misma forma (<c>application/problem+json</c>): título y detalle en
/// español según el código de estado, ruta de la solicitud e identificadores para rastrearla.
/// </summary>
public static class ApiProblemDetails
{
    public const string ValidationDetail = "La solicitud no es válida.";

    private static readonly Dictionary<int, string> Titles = new()
    {
        [StatusCodes.Status400BadRequest] = "Solicitud inválida",
        [StatusCodes.Status401Unauthorized] = "No autenticado",
        [StatusCodes.Status403Forbidden] = "Acceso denegado",
        [StatusCodes.Status404NotFound] = "No encontrado",
        [StatusCodes.Status405MethodNotAllowed] = "Método no permitido",
        [StatusCodes.Status409Conflict] = "Conflicto",
        [StatusCodes.Status412PreconditionFailed] = "Precondición fallida",
        [StatusCodes.Status413PayloadTooLarge] = "Cuerpo demasiado grande",
        [StatusCodes.Status415UnsupportedMediaType] = "Tipo de contenido no admitido",
        [StatusCodes.Status429TooManyRequests] = "Demasiadas solicitudes",
        [StatusCodes.Status500InternalServerError] = "Error interno"
    };

    private static readonly Dictionary<int, string> Details = new()
    {
        [StatusCodes.Status401Unauthorized] = "Envía un token vigente en la cabecera Authorization: Bearer.",
        [StatusCodes.Status403Forbidden] = "Tu rol no permite esta operación.",
        [StatusCodes.Status404NotFound] = "El recurso no existe.",
        [StatusCodes.Status405MethodNotAllowed] = "El recurso no admite ese método.",
        [StatusCodes.Status413PayloadTooLarge] = "El cuerpo de la solicitud supera el tamaño permitido.",
        [StatusCodes.Status415UnsupportedMediaType] = "Envía el cuerpo como application/json.",
        [StatusCodes.Status429TooManyRequests] = "Has superado el límite de solicitudes. Espera antes de reintentar."
    };

    public static void Customize(ProblemDetailsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var problem = context.ProblemDetails;
        var httpContext = context.HttpContext;
        var status = problem.Status ?? httpContext.Response.StatusCode;

        problem.Status = status;
        if (Titles.TryGetValue(status, out var title))
        {
            problem.Title = title;
        }

        if (string.IsNullOrEmpty(problem.Detail) && Details.TryGetValue(status, out var detail))
        {
            problem.Detail = detail;
        }

        problem.Instance ??= httpContext.Request.Path;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        if (httpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId) && correlationId is not null)
        {
            problem.Extensions["correlationId"] = correlationId;
        }
    }
}
