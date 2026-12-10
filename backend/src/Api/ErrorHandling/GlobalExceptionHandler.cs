using System.Data.Common;
using Asisya.Application.Common;
using Asisya.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Asisya.Api.ErrorHandling;

/// <summary>Traduce las excepciones de la aplicación a respuestas HTTP con formato <c>ProblemDetails</c>.</summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string UnexpectedDetail = "Ocurrió un error inesperado.";
    private const string RejectedTextDetail = "La solicitud contiene texto con caracteres que no se pueden guardar ni buscar.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // El cliente cortó la conexión: no hay a quién responder.
            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("Solicitud cancelada por el cliente: {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            }

            return true;
        }

        var status = StatusFor(exception);
        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Error no controlado en {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Solicitud rechazada con {Status} en {Method} {Path}: {Reason}",
                status,
                httpContext.Request.Method,
                httpContext.Request.Path,
                exception.Message);
        }

        var problem = exception is ValidationFailedException validation
            ? new HttpValidationProblemDetails(validation.Errors.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal))
            : new ProblemDetails();

        problem.Status = status;
        problem.Detail = DetailFor(exception, status);

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    public static int StatusFor(Exception exception) => exception switch
    {
        ValidationFailedException => StatusCodes.Status400BadRequest,
        DomainException => StatusCodes.Status400BadRequest,
        UnauthorizedAppException => StatusCodes.Status401Unauthorized,
        NotFoundException => StatusCodes.Status404NotFound,
        ConflictException => StatusCodes.Status409Conflict,
        PreconditionFailedException => StatusCodes.Status412PreconditionFailed,
        BadHttpRequestException badRequest => badRequest.StatusCode,
        _ when IsRejectedText(exception) => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status500InternalServerError
    };

    /// <summary>
    /// La base rechazó un texto por su codificación (por ejemplo, U+0000). Los validadores ya lo impiden en
    /// cada entrada; si aun así ocurre, sigue siendo un dato inválido del cliente y no un fallo del servidor.
    /// </summary>
    private static bool IsRejectedText(Exception exception) =>
        (exception as DbException ?? exception.InnerException as DbException)?.SqlState is "22021" or "22P05";

    private string DetailFor(Exception exception, int status)
    {
        if (status < StatusCodes.Status500InternalServerError)
        {
            return exception switch
            {
                BadHttpRequestException => ApiProblemDetails.ValidationDetail,
                _ when IsRejectedText(exception) => RejectedTextDetail,
                _ => exception.Message
            };
        }

        // Fuera de desarrollo no se filtran detalles internos.
        return environment.IsDevelopment() ? exception.Message : UnexpectedDetail;
    }
}
