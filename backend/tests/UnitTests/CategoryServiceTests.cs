using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Asisya.Domain.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Moq;

namespace Asisya.UnitTests;

public sealed class CategoryServiceTests
{
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IValidator<CreateCategoryRequestDto>> _validator = new();
    private readonly Mock<ICategoryCache> _cache = new();

    [Fact]
    public async Task Create_rejects_a_duplicated_name()
    {
        _validator.Setup(validator => validator.ValidateAsync(It.IsAny<CreateCategoryRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _categories.Setup(repository => repository.ExistsByNameAsync("SERVIDORES", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = CreateService();

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(new CreateCategoryRequestDto { Name = "SERVIDORES" }, CancellationToken.None));

        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_persists_a_default_picture_and_clears_the_cache()
    {
        _validator.Setup(validator => validator.ValidateAsync(It.IsAny<CreateCategoryRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _categories.Setup(repository => repository.ExistsByNameAsync("CLOUD", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = CreateService();
        var created = await service.CreateAsync(new CreateCategoryRequestDto { Name = "CLOUD", Description = "Servicios" }, CancellationToken.None);

        Assert.Equal("CLOUD", created.Name);
        Assert.True(created.HasPicture);
        Assert.Equal("image/svg+xml", created.PictureContentType);
        _categories.Verify(repository => repository.AddAsync(It.Is<Domain.Entities.Category>(category => category.Picture.Length > 0), It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(cache => cache.Invalidate(), Times.Once);
    }

    private CategoryService CreateService() =>
        new(_categories.Object, _unitOfWork.Object, _validator.Object, _cache.Object);
}
