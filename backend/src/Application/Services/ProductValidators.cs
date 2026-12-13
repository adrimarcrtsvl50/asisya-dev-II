using Asisya.Application.Common;
using Asisya.Application.Dtos;
using FluentValidation;

namespace Asisya.Application.Services;

/// <summary>Validadores de la consulta, el alta y la actualización de productos.</summary>
public sealed record ProductValidators(
    IValidator<ProductQuery> Query,
    IValidator<CreateProductRequestDto> Create,
    IValidator<UpdateProductRequestDto> Update);
