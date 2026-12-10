using FluentValidation;
using FluentValidation.Results;

namespace Asisya.Application.Common;

/// <summary>La solicitud no cumple las reglas de validación (HTTP 400). Las claves van en camelCase, como el JSON.</summary>
public sealed class ValidationFailedException : Exception
{
    private const string DefaultMessage = "La solicitud no es válida.";

    public ValidationFailedException()
        : this(DefaultMessage)
    {
    }

    public ValidationFailedException(string message)
        : base(message)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationFailedException(ValidationResult result)
        : base(DefaultMessage)
    {
        ArgumentNullException.ThrowIfNull(result);

        Errors = result.Errors
            .GroupBy(error => ToCamelCasePath(error.PropertyName), StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage).Distinct().ToArray(),
                StringComparer.Ordinal);
    }

    /// <summary>Error de validación sobre un único campo, por ejemplo una referencia que no existe.</summary>
    public ValidationFailedException(string field, string message)
        : base(DefaultMessage)
    {
        Errors = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [ToCamelCasePath(field)] = [message]
        };
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    /// <summary>Convierte <c>Items[3].ProductName</c> en <c>items[3].productName</c>.</summary>
    public static string ToCamelCasePath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        var segments = path.Split('.');
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];
            if (segment.Length > 0 && char.IsUpper(segment[0]))
            {
                segments[index] = char.ToLowerInvariant(segment[0]) + segment[1..];
            }
        }

        return string.Join('.', segments);
    }
}

public static class ValidatorExtensions
{
    /// <summary>Valida y lanza <see cref="ValidationFailedException"/> si la instancia no cumple las reglas.</summary>
    public static async Task EnsureValidAsync<T>(this IValidator<T> validator, T instance, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(validator);

        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (!result.IsValid)
        {
            throw new ValidationFailedException(result);
        }
    }
}
