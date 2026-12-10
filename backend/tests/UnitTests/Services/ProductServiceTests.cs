using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Services;
using Asisya.Application.Validation;
using Asisya.Domain.Exceptions;
using FluentAssertions;
using Moq;

namespace Asisya.UnitTests.Services;

public sealed class ProductServiceTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<ISupplierRepository> _suppliers = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly PassThroughCache _cache = new();

    [Fact]
    public async Task Get_returns_the_detail_with_the_category_picture()
    {
        var id = Guid.NewGuid();
        var picture = new byte[] { 137, 80, 78, 71 };
        _products.Setup(repository => repository.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(Sample(id, picture));

        var detail = await CreateService().GetAsync(id, CancellationToken.None);

        detail.ProductId.Should().Be(id);
        detail.CategoryName.Should().Be("SERVIDORES");
        detail.CategoryPictureBase64.Should().Be(Convert.ToBase64String(picture));
        _products.Verify(repository => repository.GetByIdAsync(id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Get_throws_when_the_product_does_not_exist()
    {
        var id = Guid.NewGuid();
        _products.Setup(repository => repository.GetByIdAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync((ProductReadModel?)null);

        var act = () => CreateService().GetAsync(id, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Search_returns_the_page_from_the_repository()
    {
        var id = Guid.NewGuid();
        _products.Setup(repository => repository.SearchAsync(It.IsAny<ProductQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<ProductReadModel> { Sample(id, []) }, 1));

        var page = await CreateService().SearchAsync(new ProductQuery { Page = 1, PageSize = 10, Search = "ProLiant" }, CancellationToken.None);

        page.TotalCount.Should().Be(1);
        page.PageSize.Should().Be(10);
        page.Items.Should().ContainSingle(item => item.ProductId == id && item.ProductName == "ProLiant DL380");
    }

    private ProductService CreateService() =>
        new(
            _products.Object,
            _categories.Object,
            _suppliers.Object,
            _unitOfWork.Object,
            _cache,
            new CreateProductRequestValidator(),
            new UpdateProductRequestValidator());

    private static ProductReadModel Sample(Guid id, byte[] picture) => new()
    {
        Id = id,
        ProductName = "ProLiant DL380",
        SupplierId = Guid.NewGuid(),
        SupplierName = "Andes Rack",
        CategoryId = Guid.NewGuid(),
        CategoryName = "SERVIDORES",
        CategoryPicture = picture,
        CategoryPictureContentType = "image/png",
        QuantityPerUnit = "1U rack",
        UnitPrice = 3450m,
        UnitsInStock = 25,
        CreatedAt = DateTime.UtcNow
    };

    private sealed class PassThroughCache : ICatalogCache
    {
        public int ProductVersion { get; private set; } = 1;

        public Task<T> GetOrCreateAsync<T>(
            string key,
            TimeSpan ttl,
            Func<CancellationToken, Task<T>> factory,
            CancellationToken cancellationToken) =>
            factory(cancellationToken);

        public void InvalidateProducts() => ProductVersion++;
    }
}
