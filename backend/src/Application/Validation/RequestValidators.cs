using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using FluentValidation;

namespace Asisya.Application.Validation;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequestDto>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre admite hasta 100 caracteres.");

        RuleFor(request => request.Description)
            .MaximumLength(500).WithMessage("La descripción admite hasta 500 caracteres.");

        RuleFor(request => request.PictureBase64)
            .Must(value => string.IsNullOrWhiteSpace(value) || IsBase64(value))
            .WithMessage("La foto debe enviarse en base64.");

        RuleFor(request => request.PictureContentType)
            .MaximumLength(80);
    }

    private static bool IsBase64(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 200_000)
        {
            return false;
        }

        try
        {
            _ = Convert.FromBase64String(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequestDto>
{
    public CreateProductRequestValidator()
    {
        RuleFor(request => request.ProductName)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MinimumLength(2).WithMessage("El nombre debe tener al menos 2 caracteres.")
            .MaximumLength(200);

        RuleFor(request => request.QuantityPerUnit)
            .MaximumLength(100);

        RuleFor(request => request.UnitPrice)
            .GreaterThanOrEqualTo(0).WithMessage("El precio no puede ser negativo.");

        RuleFor(request => request.UnitsInStock)
            .GreaterThanOrEqualTo(0).WithMessage("El stock no puede ser negativo.");

        RuleFor(request => request.UnitsOnOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Las unidades pedidas no pueden ser negativas.");

        RuleFor(request => request.ReorderLevel)
            .GreaterThanOrEqualTo(0).WithMessage("El punto de reorden no puede ser negativo.");

        RuleFor(request => request.CategoryId)
            .NotEmpty().WithMessage("La categoría es obligatoria.");

        RuleFor(request => request.SupplierId)
            .NotEmpty().WithMessage("El proveedor es obligatorio.");
    }
}

public sealed class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequestDto>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(request => request.ProductName)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MinimumLength(2).WithMessage("El nombre debe tener al menos 2 caracteres.")
            .MaximumLength(200);

        RuleFor(request => request.QuantityPerUnit)
            .MaximumLength(100);

        RuleFor(request => request.UnitPrice)
            .GreaterThanOrEqualTo(0).WithMessage("El precio no puede ser negativo.");

        RuleFor(request => request.UnitsInStock)
            .GreaterThanOrEqualTo(0).WithMessage("El stock no puede ser negativo.");

        RuleFor(request => request.UnitsOnOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Las unidades pedidas no pueden ser negativas.");

        RuleFor(request => request.ReorderLevel)
            .GreaterThanOrEqualTo(0).WithMessage("El punto de reorden no puede ser negativo.");

        RuleFor(request => request.CategoryId)
            .NotEmpty().WithMessage("La categoría es obligatoria.");

        RuleFor(request => request.SupplierId)
            .NotEmpty().WithMessage("El proveedor es obligatorio.");
    }
}

public sealed class BulkCreateRequestValidator : AbstractValidator<BulkGenerateProductsRequestDto>
{
    public BulkCreateRequestValidator()
    {
        RuleFor(request => request.ResolvedCount)
            .InclusiveBetween(1, CatalogRules.MaxBulkQuantity)
            .WithName("Count")
            .WithMessage($"La cantidad debe estar entre 1 y {CatalogRules.MaxBulkQuantity}.");

        RuleFor(request => request.Mode)
            .Must(mode => mode.Equals("sync", StringComparison.OrdinalIgnoreCase) || mode.Equals("async", StringComparison.OrdinalIgnoreCase))
            .WithMessage("El modo debe ser sync o async.");

        RuleFor(request => request.CategoryNames)
            .Must(names => names is null || (names.Count is > 0 and <= 20 && names.All(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 100)))
            .WithMessage("Indica entre 1 y 20 categorías, por ejemplo SERVIDORES y CLOUD.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Username)
            .NotEmpty().WithMessage("El usuario es obligatorio.")
            .MaximumLength(80);

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("La contraseña es obligatoria.")
            .MaximumLength(100);
    }
}
