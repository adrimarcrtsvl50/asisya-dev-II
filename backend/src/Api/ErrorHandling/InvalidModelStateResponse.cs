using System.Text.Json;
using Asisya.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Asisya.Api.ErrorHandling;

/// <summary>
/// Respuesta para los errores de enlace del modelo (JSON mal formado, tipos incorrectos en la ruta o la consulta).
/// Usa la misma forma que los errores de validación de la aplicación: claves en camelCase y mensajes en español.
/// </summary>
public static class InvalidModelStateResponse
{
    private const string BodyKey = "body";
    private const string InvalidJson = "El cuerpo no es un JSON válido o trae un tipo de dato incorrecto.";

    public static IActionResult Create(ActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext,
            context.ModelState,
            StatusCodes.Status400BadRequest,
            detail: ApiProblemDetails.ValidationDetail);

        problem.Errors.Clear();
        foreach (var (key, entry) in context.ModelState)
        {
            if (entry.Errors.Count == 0)
            {
                continue;
            }

            var name = NormalizeKey(key);
            var messages = entry.Errors.Select(error => Describe(key, error)).Distinct().ToArray();
            problem.Errors[name] = problem.Errors.TryGetValue(name, out var existing)
                ? [.. existing.Union(messages)]
                : messages;
        }

        var result = new BadRequestObjectResult(problem);
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    /// <summary>Mensajes en español para los errores de enlace más comunes.</summary>
    public static void Localize(DefaultModelBindingMessageProvider messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"El valor '{value}' no es válido para {field}.");
        messages.SetMissingBindRequiredValueAccessor(field => $"Falta el valor de {field}.");
        messages.SetMissingKeyOrValueAccessor(() => "Falta un valor.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "El cuerpo de la solicitud es obligatorio.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"El valor '{value}' no es válido.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor no es válido.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número.");
        messages.SetUnknownValueIsInvalidAccessor(field => $"El valor no es válido para {field}.");
        messages.SetValueIsInvalidAccessor(value => $"El valor '{value}' no es válido.");
        messages.SetValueMustBeANumberAccessor(field => $"{field} debe ser un número.");
        messages.SetValueMustNotBeNullAccessor(field => $"{field} no puede ser nulo.");
    }

    private static string NormalizeKey(string key)
    {
        if (string.IsNullOrEmpty(key) || key == "$" || string.Equals(key, "request", StringComparison.OrdinalIgnoreCase))
        {
            return BodyKey;
        }

        var path = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return ValidationFailedException.ToCamelCasePath(path);
    }

    private static string Describe(string key, ModelError error)
    {
        // Los fallos del deserializador traen mensajes técnicos en inglés: se sustituyen por uno claro.
        if (error.Exception is JsonException || key.StartsWith('$'))
        {
            return InvalidJson;
        }

        return string.IsNullOrWhiteSpace(error.ErrorMessage) ? "El valor no es válido." : error.ErrorMessage;
    }
}
