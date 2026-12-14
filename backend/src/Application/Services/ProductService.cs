using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;

namespace Asisya.Application.Services;

public sealed class ProductService(
    IProductRepository products,
    ProductReferences references,
    IUnitOfWork unitOfWork,
    ICatalogCache cache,
    CategoryPictureReader pictures,
    ProductValidators validators,
    TimeProvider clock)
{
    private static readonly TimeSpan ListTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DetailTtl = TimeSpan.FromMinutes(5);

    public async Task<PagedResultDto<ProductListItemDto>> SearchAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        query.Normalize();
        await validators.Query.EnsureValidAsync(query, cancellationToken);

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
        await validators.Create.EnsureValidAsync(request, cancellationToken);
        await references.EnsureExistAsync(request, cancellationToken);

        var product = ProductMapper.ToEntity(request, Guid.NewGuid(), clock.GetStorableUtcNow());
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
        await validators.Update.EnsureValidAsync(request, cancellationToken);

        var product = await products.GetTrackedByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("El producto no existe.");

        if (expectedVersions is not null && !expectedVersions.Contains(product.Version))
        {
            throw new PreconditionFailedException("El producto cambió desde que lo consultaste. Vuelve a cargarlo e inténtalo de nuevo.");
        }

        await references.EnsureExistAsync(request, cancellationToken);
        product.Update(ProductMapper.ToData(request));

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
        var (items, counts) = await products.SearchAsync(query, cancellationToken);
        return new PagedResultDto<ProductListItemDto>
        {
            Items = items.Select(ProductMapper.ToListItem).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = counts.Total,
            DiscontinuedCount = counts.Discontinued,
            LowStockCount = counts.LowStock
        };
    }
}
