using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;

namespace Asisya.Application.Services;

/// <summary>
/// Lee la foto de una categoría pasando por la caché. La foto se guarda una vez por categoría,
/// no una vez por cada producto que la muestra.
/// </summary>
public sealed class CategoryPictureReader(ICategoryRepository categories, ICatalogCache cache)
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);

    public Task<CategoryPicture> GetAsync(Guid categoryId, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            CacheRegions.Categories,
            $"picture:{categoryId:N}",
            Ttl,
            async token => await categories.GetPictureAsync(categoryId, token)
                ?? throw new NotFoundException("La categoría no existe."),
            cancellationToken);
}
