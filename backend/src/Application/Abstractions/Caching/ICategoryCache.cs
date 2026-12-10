using Asisya.Application.Dtos;

namespace Asisya.Application.Abstractions.Caching;

public interface ICategoryCache
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(
        Func<CancellationToken, Task<IReadOnlyList<CategoryDto>>> factory,
        CancellationToken cancellationToken);

    void Invalidate();
}
