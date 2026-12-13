using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Common;
using Asisya.Application.Dtos;

namespace Asisya.Application.Services;

/// <summary>Comprueba que la categoría y el proveedor de un producto existan antes de guardarlo.</summary>
public sealed class ProductReferences(ICategoryRepository categories, ISupplierRepository suppliers)
{
    public async Task EnsureExistAsync(ProductWriteRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await categories.ExistsAsync(request.CategoryId, cancellationToken))
        {
            throw new ValidationFailedException(nameof(request.CategoryId), "La categoría no existe.");
        }

        if (!await suppliers.ExistsAsync(request.SupplierId, cancellationToken))
        {
            throw new ValidationFailedException(nameof(request.SupplierId), "El proveedor no existe.");
        }
    }
}
