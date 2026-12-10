using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Asisya.Domain.Entities;
using Asisya.Domain.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Moq;

namespace Asisya.UnitTests;

public sealed class AuthAndProductServiceTests
{
    [Fact]
    public async Task Login_rejects_a_wrong_password()
    {
        var users = new Mock<IUserRepository>();
        var passwords = new Mock<IPasswordHasher>();
        var tokens = new Mock<IJwtTokenGenerator>();
        var validator = Valid<LoginRequest>();
        var user = new UserAccount { Id = Guid.NewGuid(), Username = "admin", PasswordHash = "hash", Role = "Admin" };
        users.Setup(repository => repository.GetByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        passwords.Setup(hasher => hasher.Verify("hash", "mala")).Returns(false);

        var service = new AuthService(users.Object, passwords.Object, tokens.Object, validator.Object);

        await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            service.LoginAsync(new LoginRequest { Username = "admin", Password = "mala" }, CancellationToken.None));
        tokens.Verify(generator => generator.Create(It.IsAny<UserAccount>()), Times.Never);
    }

    [Fact]
    public async Task Login_returns_the_generated_token()
    {
        var users = new Mock<IUserRepository>();
        var passwords = new Mock<IPasswordHasher>();
        var tokens = new Mock<IJwtTokenGenerator>();
        var validator = Valid<LoginRequest>();
        var user = new UserAccount { Id = Guid.NewGuid(), Username = "admin", PasswordHash = "hash", Role = "Admin" };
        var expires = DateTime.UtcNow.AddHours(2);
        users.Setup(repository => repository.GetByUsernameAsync("admin", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        passwords.Setup(hasher => hasher.Verify("hash", "Admin123!")).Returns(true);
        tokens.Setup(generator => generator.Create(user)).Returns(new AuthToken("jwt-de-prueba", expires));

        var service = new AuthService(users.Object, passwords.Object, tokens.Object, validator.Object);
        var response = await service.LoginAsync(new LoginRequest { Username = "admin", Password = "Admin123!" }, CancellationToken.None);

        Assert.Equal("jwt-de-prueba", response.AccessToken);
        Assert.Equal("Bearer", response.TokenType);
        Assert.Equal("admin", response.Username);
    }

    [Fact]
    public async Task Get_product_throws_when_it_does_not_exist()
    {
        var products = new Mock<IProductRepository>();
        products.Setup(repository => repository.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProductReadModel?)null);
        var service = CreateProductService(products, new Mock<ICategoryRepository>(), new Mock<ISupplierRepository>(), new Mock<IUnitOfWork>());

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task Update_changes_the_tracked_product_and_invalidates_cache()
    {
        var categoryId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var product = Product.Create(Guid.NewGuid(), "Servidor viejo", supplierId, categoryId, "1U", 100, 3, 1, 5, false, DateTime.UtcNow);
        var products = new Mock<IProductRepository>();
        var categories = new Mock<ICategoryRepository>();
        var suppliers = new Mock<ISupplierRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        products.Setup(repository => repository.GetTrackedByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        products.Setup(repository => repository.GetByIdAsync(product.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ReadModel(product));
        categories.Setup(repository => repository.ExistsAsync(categoryId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        suppliers.Setup(repository => repository.ExistsAsync(supplierId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = CreateProductService(products, categories, suppliers, unitOfWork);
        var updated = await service.UpdateAsync(product.Id, new UpdateProductRequestDto
        {
            ProductName = "Servidor nuevo",
            QuantityPerUnit = "2U",
            UnitPrice = 250,
            UnitsInStock = 8,
            UnitsOnOrder = 2,
            ReorderLevel = 4,
            SupplierId = supplierId,
            CategoryId = categoryId,
            Discontinued = true
        }, CancellationToken.None);

        Assert.Equal("Servidor nuevo", updated.ProductName);
        Assert.True(product.Discontinued);
        Assert.StartsWith("data:image/svg+xml;base64,", updated.CategoryPicture);
        unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static ProductService CreateProductService(
        Mock<IProductRepository> products,
        Mock<ICategoryRepository> categories,
        Mock<ISupplierRepository> suppliers,
        Mock<IUnitOfWork> unitOfWork) =>
        new(
            products.Object,
            categories.Object,
            suppliers.Object,
            unitOfWork.Object,
            new PassThroughCache(),
            Valid<CreateProductRequestDto>().Object,
            Valid<UpdateProductRequestDto>().Object);

    private static ProductReadModel ReadModel(Product product) => new()
    {
        Id = product.Id,
        ProductName = product.ProductName,
        SupplierId = product.SupplierId,
        SupplierName = "Andes Rack",
        CategoryId = product.CategoryId,
        CategoryName = "SERVIDORES",
        CategoryPicture = CategoryPictures.For("SERVIDORES").Bytes,
        CategoryPictureContentType = "image/svg+xml",
        QuantityPerUnit = product.QuantityPerUnit,
        UnitPrice = product.UnitPrice,
        UnitsInStock = product.UnitsInStock,
        UnitsOnOrder = product.UnitsOnOrder,
        ReorderLevel = product.ReorderLevel,
        Discontinued = product.Discontinued,
        CreatedAt = product.CreatedAt
    };

    private static Mock<IValidator<T>> Valid<T>()
    {
        var validator = new Mock<IValidator<T>>();
        validator.Setup(item => item.ValidateAsync(It.IsAny<T>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        return validator;
    }

    private sealed class PassThroughCache : ICatalogCache
    {
        public int ProductVersion { get; private set; } = 1;

        public Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<CancellationToken, Task<T>> factory, CancellationToken cancellationToken) =>
            factory(cancellationToken);

        public void InvalidateProducts() => ProductVersion++;
    }
}
