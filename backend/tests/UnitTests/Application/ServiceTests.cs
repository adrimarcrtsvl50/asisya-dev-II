using Asisya.Application;
using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Asisya.Application.Validation;
using Asisya.Domain.Entities;
using Asisya.UnitTests.Support;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace Asisya.UnitTests.Application;

public sealed class AuthServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordHasher> _passwords = new();
    private readonly Mock<IJwtTokenGenerator> _tokens = new();

    private AuthService Service => new(_users.Object, _passwords.Object, _tokens.Object, new LoginRequestValidator());

    [Fact]
    public async Task Login_returns_a_bearer_token_for_valid_credentials()
    {
        var user = TestData.User();
        var expires = TestData.Now.AddHours(2);
        _users.Setup(repository => repository.FindByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _passwords.Setup(hasher => hasher.Verify("hash", "Admin123!")).Returns(true);
        _tokens.Setup(generator => generator.Create(user)).Returns(new AuthToken("jwt", expires));

        var response = await Service.LoginAsync(new LoginRequest { Username = " admin ", Password = "Admin123!" }, CancellationToken.None);

        response.Should().Be(new LoginResponse("jwt", expires, "Bearer", "admin", "Admin"));
    }

    [Fact]
    public async Task Login_rejects_a_wrong_password_without_issuing_a_token()
    {
        _users.Setup(repository => repository.FindByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(TestData.User());
        _passwords.Setup(hasher => hasher.Verify("hash", "mala")).Returns(false);

        var act = () => Service.LoginAsync(new LoginRequest { Username = "admin", Password = "mala" }, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAppException>().WithMessage("Usuario o contraseña incorrectos.");
        _tokens.Verify(generator => generator.Create(It.IsAny<UserAccount>()), Times.Never);
    }

    [Fact]
    public async Task Login_spends_the_same_effort_when_the_user_does_not_exist()
    {
        _users.Setup(repository => repository.FindByUsernameAsync("nadie", It.IsAny<CancellationToken>())).ReturnsAsync((UserAccount?)null);

        var act = () => Service.LoginAsync(new LoginRequest { Username = "nadie", Password = "x" }, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAppException>().WithMessage("Usuario o contraseña incorrectos.");
        _passwords.Verify(hasher => hasher.Hash("x"), Times.Once);
    }

    [Fact]
    public async Task Login_validates_the_request_before_touching_the_repository()
    {
        var act = () => Service.LoginAsync(new LoginRequest(), CancellationToken.None);

        await act.Should().ThrowAsync<ValidationFailedException>();
        _users.VerifyNoOtherCalls();
    }
}

public sealed class CategoryServiceTests
{
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly RecordingCache _cache = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));

    private CategoryService Service => new(
        _categories.Object,
        _unitOfWork.Object,
        _cache,
        new CategoryPictureReader(_categories.Object, _cache),
        new CreateCategoryRequestValidator(),
        _clock);

    [Fact]
    public async Task Create_assigns_a_default_picture_and_invalidates_the_cache()
    {
        Category? saved = null;
        _categories.Setup(repository => repository.AddAsync(It.IsAny<Category>(), It.IsAny<CancellationToken>()))
            .Callback<Category, CancellationToken>((category, _) => saved = category)
            .Returns(Task.CompletedTask);

        var created = await Service.CreateAsync(new CreateCategoryRequestDto { Name = " CLOUD ", Description = "Servicios" }, CancellationToken.None);

        created.Name.Should().Be("CLOUD");
        created.HasPicture.Should().BeTrue();
        created.PictureContentType.Should().Be("image/svg+xml");
        created.PictureUrl.Should().Be($"/Category/{created.Id}/picture");
        created.CreatedAt.Should().Be(TestData.Now);
        saved!.Picture.Should().NotBeEmpty();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cache.Invalidations.Should().Equal(CacheRegions.Categories);
    }

    [Fact]
    public async Task Create_keeps_the_uploaded_picture()
    {
        Category? saved = null;
        _categories.Setup(repository => repository.AddAsync(It.IsAny<Category>(), It.IsAny<CancellationToken>()))
            .Callback<Category, CancellationToken>((category, _) => saved = category)
            .Returns(Task.CompletedTask);
        var request = new CreateCategoryRequestDto
        {
            Name = "REDES",
            PictureBase64 = Convert.ToBase64String(TestData.Png),
            PictureContentType = " IMAGE/PNG "
        };

        await Service.CreateAsync(request, CancellationToken.None);

        saved!.Picture.Should().Equal(TestData.Png);
        saved.PictureContentType.Should().Be("image/png");
    }

    [Fact]
    public async Task Create_rejects_a_duplicated_name()
    {
        _categories.Setup(repository => repository.ExistsByNameAsync("SERVIDORES", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var act = () => Service.CreateAsync(new CreateCategoryRequestDto { Name = "SERVIDORES" }, CancellationToken.None);

        await act.Should().ThrowAsync<ConflictException>().WithMessage("La categoría 'SERVIDORES' ya existe.");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_rejects_an_invalid_request()
    {
        var act = () => Service.CreateAsync(new CreateCategoryRequestDto(), CancellationToken.None);

        (await act.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("name");
    }

    [Fact]
    public async Task List_goes_through_the_cache_and_maps_the_summaries()
    {
        var summary = TestData.Summary("CLOUD");
        _categories.Setup(repository => repository.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([summary]);

        var list = await Service.ListAsync(CancellationToken.None);

        list.Should().ContainSingle().Which.Id.Should().Be(summary.Id);
        _cache.Requests.Should().Equal($"{CacheRegions.Categories}:list");
    }

    [Fact]
    public async Task Get_returns_the_category_or_fails_when_it_is_missing()
    {
        var summary = TestData.Summary();
        _categories.Setup(repository => repository.GetSummaryAsync(summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(summary);

        (await Service.GetAsync(summary.Id, CancellationToken.None)).Name.Should().Be("SERVIDORES");
        await FluentActions.Invoking(() => Service.GetAsync(Guid.NewGuid(), CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>().WithMessage("La categoría no existe.");
    }

    [Fact]
    public async Task GetPicture_caches_the_picture_per_category()
    {
        var id = Guid.NewGuid();
        _categories.Setup(repository => repository.GetPictureAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CategoryPicture(TestData.Png, "image/png"));

        var picture = await Service.GetPictureAsync(id, CancellationToken.None);

        picture.Content.Should().Equal(TestData.Png);
        _cache.Requests.Should().Equal($"{CacheRegions.Categories}:picture:{id:N}");
        await FluentActions.Invoking(() => Service.GetPictureAsync(Guid.NewGuid(), CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>();
    }
}

public sealed class ProductServiceTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<ISupplierRepository> _suppliers = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly RecordingCache _cache = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));

    public ProductServiceTests()
    {
        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _suppliers.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _categories.Setup(repository => repository.GetPictureAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CategoryPicture(TestData.Png, "image/png"));
    }

    private ProductService Service => new(
        _products.Object,
        _categories.Object,
        _suppliers.Object,
        _unitOfWork.Object,
        _cache,
        new CategoryPictureReader(_categories.Object, _cache),
        new ProductQueryValidator(),
        new CreateProductRequestValidator(),
        new UpdateProductRequestValidator(),
        _clock);

    [Fact]
    public async Task Search_returns_the_page_and_caches_it_when_there_is_no_free_text()
    {
        var model = TestData.ReadModel();
        _products.Setup(repository => repository.SearchAsync(It.IsAny<ProductQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<ProductReadModel> { model }, 31));

        var page = await Service.SearchAsync(new ProductQuery { Page = 2, PageSize = 10 }, CancellationToken.None);

        page.Items.Should().ContainSingle().Which.ProductId.Should().Be(model.Id);
        page.Page.Should().Be(2);
        page.PageSize.Should().Be(10);
        page.TotalCount.Should().Be(31);
        page.TotalPages.Should().Be(4);
        _cache.Requests.Should().ContainSingle().Which.Should().StartWith($"{CacheRegions.Products}:list:");
    }

    [Fact]
    public async Task Search_with_free_text_skips_the_cache()
    {
        _products.Setup(repository => repository.SearchAsync(It.IsAny<ProductQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<ProductReadModel>(), 0));

        await Service.SearchAsync(new ProductQuery { Search = "  atlas " }, CancellationToken.None);

        _cache.Requests.Should().BeEmpty();
        _products.Verify(repository => repository.SearchAsync(It.Is<ProductQuery>(query => query.Search == "atlas"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Search_rejects_an_invalid_query_before_reaching_the_repository()
    {
        var act = () => Service.SearchAsync(new ProductQuery { SortBy = "foo", PageSize = 500 }, CancellationToken.None);

        var errors = (await act.Should().ThrowAsync<ValidationFailedException>()).Which.Errors;
        errors.Should().ContainKeys("sortBy", "pageSize");
        _products.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_returns_the_detail_with_the_category_picture()
    {
        var model = TestData.ReadModel(version: 15);
        _products.Setup(repository => repository.GetByIdAsync(model.Id, It.IsAny<CancellationToken>())).ReturnsAsync(model);

        var detail = await Service.GetAsync(model.Id, CancellationToken.None);

        detail.ProductId.Should().Be(model.Id);
        detail.Version.Should().Be(15u);
        detail.CategoryPicture.Should().Be($"data:image/png;base64,{Convert.ToBase64String(TestData.Png)}");
        _cache.Requests.Should().Equal(
            $"{CacheRegions.Products}:detail:{model.Id:N}",
            $"{CacheRegions.Categories}:picture:{model.CategoryId:N}");
    }

    [Fact]
    public async Task Get_fails_when_the_product_does_not_exist()
    {
        var act = () => Service.GetAsync(Guid.NewGuid(), CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("El producto no existe.");
    }

    [Fact]
    public async Task Create_saves_the_product_and_invalidates_the_cache()
    {
        Product? saved = null;
        _products.Setup(repository => repository.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()))
            .Callback<Product, CancellationToken>((product, _) => saved = product)
            .Returns(Task.CompletedTask);
        _products.Setup(repository => repository.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => TestData.ReadModel(id));

        var created = await Service.CreateAsync(TestData.CreateRequest(), CancellationToken.None);

        saved!.ProductName.Should().Be("Rack de borde");
        saved.CreatedAt.Should().Be(TestData.Now);
        created.ProductId.Should().Be(saved.Id);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cache.Invalidations.Should().Equal(CacheRegions.Products);
    }

    [Fact]
    public async Task Create_reports_which_reference_does_not_exist()
    {
        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var missingCategory = () => Service.CreateAsync(TestData.CreateRequest(), CancellationToken.None);
        (await missingCategory.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("categoryId");

        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _suppliers.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var missingSupplier = () => Service.CreateAsync(TestData.CreateRequest(), CancellationToken.None);
        (await missingSupplier.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("supplierId");

        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_rejects_an_invalid_request()
    {
        var act = () => Service.CreateAsync(TestData.CreateRequest() with { UnitPrice = -1 }, CancellationToken.None);

        (await act.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("unitPrice");
    }

    [Fact]
    public async Task Update_changes_the_tracked_product_and_invalidates_the_cache()
    {
        var product = TestData.Product();
        _products.Setup(repository => repository.GetTrackedByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        _products.Setup(repository => repository.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.ReadModel(product.Id));
        var request = TestData.UpdateRequest() with { QuantityPerUnit = null };

        await Service.UpdateAsync(product.Id, request, expectedVersions: null, CancellationToken.None);

        product.ProductName.Should().Be("Rack de borde editado");
        product.QuantityPerUnit.Should().Be(CatalogRules.DefaultQuantityPerUnit);
        product.Discontinued.Should().BeTrue();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cache.Invalidations.Should().Equal(CacheRegions.Products);
    }

    [Fact]
    public async Task Update_is_rejected_when_the_client_holds_a_stale_version()
    {
        var product = TestData.Product();
        _products.Setup(repository => repository.GetTrackedByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);

        var act = () => Service.UpdateAsync(product.Id, TestData.UpdateRequest(), [999u], CancellationToken.None);

        await act.Should().ThrowAsync<PreconditionFailedException>();
        product.ProductName.Should().Be("ProLiant DL380");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_proceeds_when_the_client_version_matches()
    {
        var product = TestData.Product();
        _products.Setup(repository => repository.GetTrackedByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        _products.Setup(repository => repository.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.ReadModel(product.Id));

        await Service.UpdateAsync(product.Id, TestData.UpdateRequest(), [5u, product.Version], CancellationToken.None);

        product.ProductName.Should().Be("Rack de borde editado");
    }

    [Fact]
    public async Task Update_fails_for_a_missing_product_or_an_invalid_request()
    {
        await FluentActions.Invoking(() => Service.UpdateAsync(Guid.NewGuid(), TestData.UpdateRequest(), null, CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>();
        await FluentActions.Invoking(() => Service.UpdateAsync(Guid.NewGuid(), TestData.UpdateRequest() with { ProductName = "" }, null, CancellationToken.None))
            .Should().ThrowAsync<ValidationFailedException>();
    }

    [Fact]
    public async Task Delete_removes_the_product_and_invalidates_the_cache()
    {
        var product = TestData.Product();
        _products.Setup(repository => repository.GetTrackedByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);

        await Service.DeleteAsync(product.Id, CancellationToken.None);

        _products.Verify(repository => repository.Remove(product), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cache.Invalidations.Should().Equal(CacheRegions.Products);
    }

    [Fact]
    public async Task Delete_fails_when_the_product_does_not_exist()
    {
        var act = () => Service.DeleteAsync(Guid.NewGuid(), CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>();
        _products.Verify(repository => repository.Remove(It.IsAny<Product>()), Times.Never);
    }
}

public sealed class SupplierServiceTests
{
    [Fact]
    public async Task List_maps_the_suppliers()
    {
        var supplier = TestData.Supplier();
        var repository = new Mock<ISupplierRepository>();
        repository.Setup(suppliers => suppliers.ListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([supplier]);

        var list = await new SupplierService(repository.Object).ListAsync(CancellationToken.None);

        list.Should().ContainSingle().Which.CompanyName.Should().Be("Andes Rack");
    }
}

public sealed class ApplicationRegistrationTests
{
    [Fact]
    public void AddApplication_registers_validators_services_and_the_clock()
    {
        var services = new ServiceCollection().AddApplication();

        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(IValidator<LoginRequest>));
        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(IValidator<ProductQuery>));
        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(IValidator<CreateProductsBatchRequestDto>));
        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(ProductService));
        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(BulkProductService));
        services.Should().Contain(descriptor => descriptor.ServiceType == typeof(TimeProvider));
        ValidatorOptions.Global.LanguageManager.Enabled.Should().BeFalse();
    }
}
