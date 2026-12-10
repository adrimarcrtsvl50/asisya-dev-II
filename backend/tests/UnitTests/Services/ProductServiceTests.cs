using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Services;
using Asisya.Application.Validation;
using Asisya.Domain.Exceptions;
using FluentAssertions;
using NSubstitute;

namespace Asisya.UnitTests.Services;

public sealed class ProductServiceTests
{
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly ISupplierRepository _suppliers = Substitute.For<ISupplierRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly PassThroughCache _cache = new();

    [Fact]
    public async Task Get_returns_the_detail_with_the_category_picture()
    {
        var id = Guid.NewGuid();
        var picture = new byte[] { 137, 80, 78, 71 };
        _products.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(Sample(id, picture));

        var detail = await CreateService().GetAsync(id, CancellationToken.None);

        detail.ProductId.Should().Be(id);
        detail.CategoryName.Should().Be("SERVIDORES");
        detail.CategoryPictureBase64.Should().Be(Convert.ToBase64String(picture));
        await _products.Received(1).GetByIdAsync(id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Get_throws_when_the_product_does_not_exist()
    {
        var id = Guid.NewGuid();
        _products.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((ProductReadModel?)null);

        var act = () => CreateService().GetAsync(id, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Search_returns_the_page_from_the_repository()
    {
        var id = Guid.NewGuid();
        _products.SearchAsync(Arg.Any<ProductQuery>(), Arg.Any<CancellationToken>())
            .Returns((new List<ProductReadModel> { Sample(id, []) }, 1));

        var page = await CreateService().SearchAsync(new ProductQuery { Page = 1, PageSize = 10, Search = "ProLiant" }, CancellationToken.None);

        page.TotalCount.Should().Be(1);
        page.PageSize.Should().Be(10);
        page.Items.Should().ContainSingle(item => item.ProductId == id && item.ProductName == "ProLiant DL380");
    }

    private ProductService CreateService() =>
        new(
            _products,
            _categories,
            _suppliers,
            _unitOfWork,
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
