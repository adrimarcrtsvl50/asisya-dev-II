using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using FluentValidation;

namespace Asisya.Application.Validation;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Username)
            .NotEmpty().WithMessage("El usuario es obligatorio.")
            .MaximumLength(UserAccount.UsernameMaxLength).WithMessage($"El usuario admite hasta {UserAccount.UsernameMaxLength} caracteres.")
            .Must(TextRules.IsSingleLine).WithMessage("El usuario no admite caracteres de control.");

        RuleFor(request => request.Password)
            .NotEmpty().WithMessage("La contraseña es obligatoria.")
            .MaximumLength(100).WithMessage("La contraseña admite hasta 100 caracteres.");
    }
}

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequestDto>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(Category.NameMaxLength).WithMessage($"El nombre admite hasta {Category.NameMaxLength} caracteres.")
            .Must(TextRules.IsSingleLine).WithMessage("El nombre no admite caracteres de control.");

        RuleFor(request => request.Description)
            .MaximumLength(Category.DescriptionMaxLength).WithMessage($"La descripción admite hasta {Category.DescriptionMaxLength} caracteres.")
            .Must(TextRules.IsFreeText).WithMessage("La descripción no admite caracteres de control, salvo saltos de línea y tabuladores.");

        When(request => !string.IsNullOrWhiteSpace(request.PictureBase64), () =>
        {
            RuleFor(request => request.PictureContentType)
                .Must(PictureInspector.IsAllowedContentType)
                .WithMessage($"El tipo de la foto debe ser uno de: {string.Join(", ", PictureInspector.AllowedContentTypes)}.");

            RuleFor(request => request.PictureBase64)
                .Custom((value, context) =>
                {
                    var bytes = DecodeBase64(value);
                    if (bytes is null)
                    {
                        context.AddFailure("La foto debe enviarse en base64 válido.");
                        return;
                    }

                    if (bytes.Length > CatalogRules.MaxPictureBytes)
                    {
                        context.AddFailure($"La foto no puede superar {CatalogRules.MaxPictureBytes / 1024} KB.");
                        return;
                    }

                    var contentType = context.InstanceToValidate.PictureContentType;
                    if (PictureInspector.IsAllowedContentType(contentType) && !PictureInspector.MatchesContent(bytes, contentType))
                    {
                        context.AddFailure("El contenido de la foto no corresponde al tipo indicado.");
                    }
                });
        });
    }

    internal static byte[]? DecodeBase64(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // Cada 4 caracteres de base64 son 3 bytes: se descarta de entrada lo que no puede caber.
        if (value.Length > (CatalogRules.MaxPictureBytes * 4 / 3) + 16)
        {
            return new byte[CatalogRules.MaxPictureBytes + 1];
        }

        var buffer = new byte[value.Length];
        return Convert.TryFromBase64String(value, buffer, out var written) ? buffer[..written] : null;
    }
}

public abstract class ProductWriteRequestValidator<T> : AbstractValidator<T>
    where T : ProductWriteRequestDto
{
    protected ProductWriteRequestValidator()
    {
        RuleFor(request => request.ProductName)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MinimumLength(2).WithMessage("El nombre debe tener al menos 2 caracteres.")
            .MaximumLength(Product.ProductNameMaxLength).WithMessage($"El nombre admite hasta {Product.ProductNameMaxLength} caracteres.")
            .Must(TextRules.IsSingleLine).WithMessage("El nombre no admite caracteres de control.");

        RuleFor(request => request.QuantityPerUnit)
            .MaximumLength(Product.QuantityPerUnitMaxLength).WithMessage($"La cantidad por unidad admite hasta {Product.QuantityPerUnitMaxLength} caracteres.")
            .Must(TextRules.IsSingleLine).WithMessage("La cantidad por unidad no admite caracteres de control.")
            .Must(quantity => string.IsNullOrWhiteSpace(quantity) || !quantity.TrimStart().StartsWith('-'))
            .WithMessage("La cantidad por unidad no puede ser negativa.");

        RuleFor(request => request.UnitPrice)
            .GreaterThanOrEqualTo(0).WithMessage("El precio no puede ser negativo.")
            .LessThanOrEqualTo(9_999_999_999_999.99m).WithMessage("El precio supera el máximo permitido.");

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

public sealed class CreateProductRequestValidator : ProductWriteRequestValidator<CreateProductRequestDto>;

public sealed class UpdateProductRequestValidator : ProductWriteRequestValidator<UpdateProductRequestDto>;

public sealed class GenerateProductsRequestValidator : AbstractValidator<GenerateProductsRequestDto>
{
    public GenerateProductsRequestValidator()
    {
        RuleFor(request => request.Count)
            .InclusiveBetween(1, CatalogRules.MaxBulkQuantity)
            .WithMessage($"La cantidad debe estar entre 1 y {CatalogRules.MaxBulkQuantity}.");

        RuleFor(request => request.Mode)
            .Must(BulkModes.IsKnown)
            .WithMessage("El modo debe ser sync o async.");

        RuleFor(request => request.Categories)
            .Must(names => names is null || (names.Count is > 0 and <= CatalogRules.MaxBulkCategories
                && names.All(name => !string.IsNullOrWhiteSpace(name)
                    && name.Trim().Length <= Category.NameMaxLength
                    && TextRules.IsSingleLine(name))))
            .WithMessage($"Indica entre 1 y {CatalogRules.MaxBulkCategories} categorías con nombre, por ejemplo SERVIDORES y CLOUD.");
    }
}

public sealed class CreateProductsBatchRequestValidator : AbstractValidator<CreateProductsBatchRequestDto>
{
    public CreateProductsBatchRequestValidator()
    {
        RuleFor(request => request.Items)
            .Must(items => items is { Count: > 0 and <= CatalogRules.MaxBatchItems })
            .WithMessage($"El lote debe tener entre 1 y {CatalogRules.MaxBatchItems} productos.");

        RuleForEach(request => request.Items)
            .NotNull().WithMessage("El producto no puede ser nulo.")
            .SetValidator(new CreateProductRequestValidator());
    }
}

public sealed class ProductQueryValidator : AbstractValidator<ProductQuery>
{
    public ProductQueryValidator()
    {
        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("La página debe ser 1 o mayor.")
            .Must((query, _) => query.PageSize > CatalogRules.MaxPageSize || query.HasAddressableOffset)
            .WithMessage("La página pedida supera el máximo admitido para ese tamaño de página.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, CatalogRules.MaxPageSize)
            .WithMessage($"El tamaño de página debe estar entre 1 y {CatalogRules.MaxPageSize}.");

        RuleFor(query => query.SortBy)
            .Must(ProductQuery.IsKnownSort)
            .WithMessage("El orden debe ser uno de: createdAt, name, price, stock.");

        RuleFor(query => query.Search)
            .MaximumLength(CatalogRules.MaxSearchLength)
            .WithMessage($"La búsqueda admite hasta {CatalogRules.MaxSearchLength} caracteres.")
            .Must(TextRules.IsSingleLine).WithMessage("La búsqueda no admite caracteres de control.")
            .Must(search => string.IsNullOrWhiteSpace(search) || ProductQuery.IsSearchable(search))
            .WithMessage($"La búsqueda debe incluir al menos {CatalogRules.MinSearchRun} letras o números seguidos.");

        RuleFor(query => query.CategoryName)
            .MaximumLength(Category.NameMaxLength)
            .WithMessage($"El nombre de la categoría admite hasta {Category.NameMaxLength} caracteres.")
            .Must(TextRules.IsSingleLine).WithMessage("El nombre de la categoría no admite caracteres de control.");

        RuleFor(query => query.MinPrice)
            .GreaterThanOrEqualTo(0).WithMessage("El precio mínimo no puede ser negativo.");

        RuleFor(query => query.MaxPrice)
            .GreaterThanOrEqualTo(0).WithMessage("El precio máximo no puede ser negativo.")
            .Must((query, max) => !max.HasValue || !query.MinPrice.HasValue || max.Value >= query.MinPrice.Value)
            .WithMessage("El precio máximo no puede ser menor que el mínimo.");

        RuleFor(query => query.MinStock)
            .GreaterThanOrEqualTo(0).WithMessage("El stock mínimo no puede ser negativo.");

        RuleFor(query => query.MaxStock)
            .GreaterThanOrEqualTo(0).WithMessage("El stock máximo no puede ser negativo.")
            .Must((query, max) => !max.HasValue || !query.MinStock.HasValue || max.Value >= query.MinStock.Value)
            .WithMessage("El stock máximo no puede ser menor que el mínimo.");
    }
}
