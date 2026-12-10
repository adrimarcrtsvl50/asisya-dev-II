using System.Text.Json;
using Asisya.Application.Common;
using Asisya.Domain.Exceptions;

namespace Asisya.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            await WriteErrorAsync(context, exception);
        }
    }

    private async Task WriteErrorAsync(HttpContext context, Exception exception)
    {
        var (status, title) = exception switch
        {
            ValidationFailedException => (StatusCodes.Status400BadRequest, "Solicitud inválida"),
            NotFoundException => (StatusCodes.Status404NotFound, "No encontrado"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflicto"),
            UnauthorizedAppException => (StatusCodes.Status401Unauthorized, "No autorizado"),
            DomainException => (StatusCodes.Status400BadRequest, "Regla de negocio"),
            _ => (StatusCodes.Status500InternalServerError, "Error interno")
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Error no controlado en {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        if (context.Response.HasStarted)
        {
            throw exception;
        }

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        var detail = exception.Message;
        if (status == StatusCodes.Status500InternalServerError && !_environment.IsDevelopment())
        {
            detail = "Ocurrió un error inesperado.";
        }

        object body = exception is ValidationFailedException validation
            ? new
            {
                type = "https://httpstatuses.io/" + status,
                title,
                status,
                detail = validation.Message,
                errors = validation.Errors
            }
            : new
            {
                type = "https://httpstatuses.io/" + status,
                title,
                status,
                detail
            };

        await context.Response.WriteAsJsonAsync(body, JsonOptions, context.RequestAborted);
    }
}
