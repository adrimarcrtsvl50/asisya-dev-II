using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using Asisya.Application.Validation;
using Asisya.Domain.Entities;
using FluentValidation;

namespace Asisya.Application.Services;

public sealed class CategoryService(
    ICategoryRepository categories,
    IUnitOfWork unitOfWork,
    ICatalogCache cache,
    CategoryPictureReader pictures,
    IValidator<CreateCategoryRequestDto> validator,
    TimeProvider clock)
{
    private static readonly TimeSpan ListTtl = TimeSpan.FromMinutes(5);

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await validator.EnsureValidAsync(request, cancellationToken);

        var name = request.Name.Trim();
        if (await categories.ExistsByNameAsync(name, cancellationToken))
        {
            throw new ConflictException($"La categoría '{name}' ya existe.");
        }

        var picture = ResolvePicture(request, name);
        var category = Category.Create(
            Guid.NewGuid(),
            name,
            request.Description,
            picture.Content,
            picture.ContentType,
            clock.GetUtcNow().UtcDateTime);

        await categories.AddAsync(category, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.InvalidateAsync(CacheRegions.Categories, cancellationToken);
        return CategoryMapper.ToDto(category);
    }

    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken cancellationToken)
    {
        var summaries = await cache.GetOrCreateAsync(
            CacheRegions.Categories,
            "list",
            ListTtl,
            categories.ListAsync,
            cancellationToken);

        return summaries.Select(CategoryMapper.ToDto).ToList();
    }

    public async Task<CategoryDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var summary = await categories.GetSummaryAsync(id, cancellationToken)
            ?? throw new NotFoundException("La categoría no existe.");
        return CategoryMapper.ToDto(summary);
    }

    public Task<CategoryPicture> GetPictureAsync(Guid id, CancellationToken cancellationToken) =>
        pictures.GetAsync(id, cancellationToken);

    private static CategoryPicture ResolvePicture(CreateCategoryRequestDto request, string name)
    {
        var uploaded = CreateCategoryRequestValidator.DecodeBase64(request.PictureBase64);
        return uploaded is null
            ? CategoryPictures.DefaultFor(name)
            : new CategoryPicture(uploaded, request.PictureContentType!.Trim().ToLowerInvariant());
    }
}
