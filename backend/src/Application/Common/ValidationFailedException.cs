using FluentValidation.Results;

namespace Asisya.Application.Common;

public sealed class ValidationFailedException : Exception
{
    public ValidationFailedException(ValidationResult result)
        : base("La solicitud no es válida.")
    {
        Errors = result.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage).Distinct().ToArray());
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
