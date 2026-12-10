using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Asisya.Domain.Entities;
using Asisya.Domain.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Asisya.UnitTests;

public sealed class BulkProductServiceTests
{
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<ISupplierRepository> _suppliers = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICatalogCache> _cache = new();
    private readonly Mock<IValidator<BulkGenerateProductsRequestDto>> _validator = new();
    private readonly Mock<IValidator<CreateProductRequestDto>> _itemValidator = new();
    private readonly Mock<IBulkJobStore> _jobs = new();
    private readonly Mock<IBulkJobQueue> _queue = new();

    public BulkProductServiceTests()
    {
        _validator.Setup(validator => validator.ValidateAsync(It.IsAny<BulkGenerateProductsRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _itemValidator.Setup(validator => validator.ValidateAsync(It.IsAny<CreateProductRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _products.Setup(repository => repository.BulkInsertAsync(It.IsAny<IReadOnlyList<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Product> batch, CancellationToken _) => batch.Count);
        _queue.Setup(queue => queue.EnqueueAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
        _suppliers.Setup(repository => repository.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Supplier> { new() { Id = Guid.NewGuid(), CompanyName = "Andes Rack" } });
    }

    [Fact]
    public async Task Sync_load_requires_both_catalog_categories()
    {
        _categories.Setup(repository => repository.GetByNamesAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Category>());

        var service = CreateService();

        var error = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateRandomAsync(new BulkGenerateProductsRequestDto { Count = 4, Mode = "sync" }, CancellationToken.None));

        Assert.Contains("SERVIDORES", error.Message);
        _products.Verify(repository => repository.BulkInsertAsync(It.IsAny<IReadOnlyList<Product>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Sync_load_distributes_products_across_both_categories()
    {
        var serversPicture = CategoryPictures.For("SERVIDORES");
        var cloudPicture = CategoryPictures.For("CLOUD");
        var servers = Category.Create(Guid.NewGuid(), "SERVIDORES", "fisicos", serversPicture.Bytes, serversPicture.ContentType, DateTime.UtcNow);
        var cloud = Category.Create(Guid.NewGuid(), "CLOUD", "nube", cloudPicture.Bytes, cloudPicture.ContentType, DateTime.UtcNow);
        _categories.Setup(repository => repository.GetByNamesAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Category> { cloud, servers });

        var service = CreateService();
        var result = await service.CreateRandomAsync(new BulkGenerateProductsRequestDto { Count = 4, Mode = "sync" }, CancellationToken.None);

        Assert.Equal("Completed", result.Status);
        Assert.Equal(4, result.Created);
        Assert.Equal("postgresql-binary-copy", result.Strategy);
        _products.Verify(repository => repository.BulkInsertAsync(
            It.Is<IReadOnlyList<Product>>(batch =>
                batch.Count(product => product.CategoryId == servers.Id) == 2 &&
                batch.Count(product => product.CategoryId == cloud.Id) == 2),
            It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(cache => cache.InvalidateProducts(), Times.Once);
    }

    [Fact]
    public async Task Async_load_enqueues_a_job_without_inserting()
    {
        var job = new BulkJobState { Id = Guid.NewGuid(), Quantity = 12, Status = "Queued", CreatedAt = DateTime.UtcNow };
        _jobs.Setup(store => store.Create(12, null)).Returns(job);

        var service = CreateService();
        var result = await service.CreateRandomAsync(new BulkGenerateProductsRequestDto { Count = 12, Mode = "async" }, CancellationToken.None);

        Assert.Equal("Queued", result.Status);
        Assert.Equal(job.Id, result.JobId);
        _queue.Verify(queue => queue.EnqueueAsync(job.Id, It.IsAny<CancellationToken>()), Times.Once);
        _products.Verify(repository => repository.BulkInsertAsync(It.IsAny<IReadOnlyList<Product>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Sync_load_honors_requested_category_names()
    {
        var picture = CategoryPictures.For("SERVIDORES");
        var servers = Category.Create(Guid.NewGuid(), "SERVIDORES", "fisicos", picture.Bytes, picture.ContentType, DateTime.UtcNow);
        _categories.Setup(repository => repository.GetByNamesAsync(
                It.Is<IReadOnlyCollection<string>>(names => names.Count == 1 && names.Contains("SERVIDORES")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Category> { servers });

        var result = await CreateService().CreateRandomAsync(
            new BulkGenerateProductsRequestDto
            {
                GenerateRandomCount = 2,
                CategoryNames = ["SERVIDORES"],
                Mode = "sync"
            },
            CancellationToken.None);

        Assert.Equal(2, result.RequestedCount);
        Assert.Equal(2, result.InsertedCount);
    }

    [Fact]
    public async Task Item_batch_inserts_each_product_with_binary_copy()
    {
        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _suppliers.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateService().CreateManyAsync(
        [
            new CreateProductRequestDto { ProductName = "Rack A", SupplierId = Guid.NewGuid(), CategoryId = Guid.NewGuid(), UnitPrice = 10 },
            new CreateProductRequestDto { ProductName = "Nube B", SupplierId = Guid.NewGuid(), CategoryId = Guid.NewGuid(), UnitPrice = 20 }
        ],
        CancellationToken.None);

        Assert.Equal("Completed", result.Status);
        Assert.Equal(2, result.Created);
        Assert.Equal(2, result.InsertedCount);
        Assert.Equal("postgresql-binary-copy", result.Strategy);
    }

    private BulkProductService CreateService() =>
        new(
            _categories.Object,
            _suppliers.Object,
            _products.Object,
            _cache.Object,
            _validator.Object,
            _itemValidator.Object,
            _jobs.Object,
            _queue.Object,
            NullLogger<BulkProductService>.Instance);
}
