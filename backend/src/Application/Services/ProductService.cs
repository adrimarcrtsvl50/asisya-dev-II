using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using FluentValidation;

namespace Asisya.Application.Services;

public sealed class ProductService(
    IProductRepository products,
    ICategoryRepository categories,
    ISupplierRepository suppliers,
    IUnitOfWork unitOfWork,
    ICatalogCache cache,
    CategoryPictureReader pictures,
    IValidator<ProductQuery> queryValidator,
    IValidator<CreateProductRequestDto> createValidator,
    IValidator<UpdateProductRequestDto> updateValidator,
    TimeProvider clock)
{
    private static readonly TimeSpan ListTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DetailTtl = TimeSpan.FromMinutes(5);

    public async Task<PagedResultDto<ProductListItemDto>> SearchAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        query.Normalize();
        await queryValidator.EnsureValidAsync(query, cancellationToken);

        if (!query.IsCacheable)
        {
            return await LoadPageAsync(query, cancellationToken);
        }

        return await cache.GetOrCreateAsync(
            CacheRegions.Products,
            $"list:{query.CacheKey()}",
            ListTtl,
            token => LoadPageAsync(query, token),
            cancellationToken);
    }

    public async Task<ProductDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await cache.GetOrCreateAsync(
            CacheRegions.Products,
            $"detail:{id:N}",
            DetailTtl,
            async token => await products.GetByIdAsync(id, token)
                ?? throw new NotFoundException("El producto no existe."),
            cancellationToken);

        var picture = await pictures.GetAsync(product.CategoryId, cancellationToken);
        return ProductMapper.ToDetail(product, picture);
    }

    public async Task<ProductDetailDto> CreateAsync(CreateProductRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await createValidator.EnsureValidAsync(request, cancellationToken);
        await EnsureReferencesExistAsync(request, cancellationToken);

        var product = ProductMapper.ToEntity(request, Guid.NewGuid(), clock.GetUtcNow().UtcDateTime);
        await products.AddAsync(product, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.InvalidateAsync(CacheRegions.Products, cancellationToken);
        return await GetAsync(product.Id, cancellationToken);
    }

    /// <param name="expectedVersions">
    /// Versiones que el cliente considera vigentes (cabecera <c>If-Match</c>). Si se indican y ninguna
    /// coincide con la actual, la actualización se rechaza.
    /// </param>
    public async Task<ProductDetailDto> UpdateAsync(
        Guid id,
        UpdateProductRequestDto request,
        IReadOnlyCollection<uint>? expectedVersions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await updateValidator.EnsureValidAsync(request, cancellationToken);

        var product = await products.GetTrackedByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("El producto no existe.");

        if (expectedVersions is not null && !expectedVersions.Contains(product.Version))
        {
            throw new PreconditionFailedException("El producto cambió desde que lo consultaste. Vuelve a cargarlo e inténtalo de nuevo.");
        }

        await EnsureReferencesExistAsync(request, cancellationToken);
        product.Update(
            request.ProductName,
            request.SupplierId,
            request.CategoryId,
            ProductMapper.QuantityPerUnitOrDefault(request.QuantityPerUnit),
            request.UnitPrice,
            request.UnitsInStock,
            request.UnitsOnOrder,
            request.ReorderLevel,
            request.Discontinued);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.InvalidateAsync(CacheRegions.Products, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await products.GetTrackedByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("El producto no existe.");

        products.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.InvalidateAsync(CacheRegions.Products, cancellationToken);
    }

    private async Task<PagedResultDto<ProductListItemDto>> LoadPageAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        var (items, total) = await products.SearchAsync(query, cancellationToken);
        return new PagedResultDto<ProductListItemDto>
        {
            Items = items.Select(ProductMapper.ToListItem).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    private async Task EnsureReferencesExistAsync(ProductWriteRequestDto request, CancellationToken cancellationToken)
    {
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
