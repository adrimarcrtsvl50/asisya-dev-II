using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using Asisya.Domain.Entities;
using Asisya.Domain.Exceptions;
using FluentValidation;

namespace Asisya.Application.Services;

public sealed class CategoryService
{
    private readonly ICategoryRepository _categories;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateCategoryRequestDto> _validator;
    private readonly ICategoryCache _cache;

    public CategoryService(
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        IValidator<CreateCategoryRequestDto> validator,
        ICategoryCache cache)
    {
        _categories = categories;
        _unitOfWork = unitOfWork;
        _validator = validator;
        _cache = cache;
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequestDto request, CancellationToken cancellationToken)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationFailedException(validation);
        }

        var name = request.Name.Trim();
        if (await _categories.ExistsByNameAsync(name, cancellationToken))
        {
            throw new ConflictException($"La categoría '{name}' ya existe.");
        }

        var (picture, contentType) = ResolvePicture(request, name);
        var category = Category.Create(Guid.NewGuid(), name, request.Description ?? string.Empty, picture, contentType, DateTime.UtcNow);

        await _categories.AddAsync(category, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _cache.Invalidate();
        return CategoryMapper.ToResponse(category);
    }

    public Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken cancellationToken) =>
        _cache.GetAllAsync(async ct =>
        {
            var categories = await _categories.ListAsync(ct);
            return categories.Select(CategoryMapper.ToResponse).ToList();
        }, cancellationToken);

    private static (byte[] Bytes, string ContentType) ResolvePicture(CreateCategoryRequestDto request, string name)
    {
        if (string.IsNullOrWhiteSpace(request.PictureBase64))
        {
            return CategoryPictures.For(name);
        }

        var contentType = string.IsNullOrWhiteSpace(request.PictureContentType)
            ? "application/octet-stream"
            : request.PictureContentType.Trim();
        return (Convert.FromBase64String(request.PictureBase64), contentType);
    }
}
