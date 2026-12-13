using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.Domain.Exceptions;
using Asisya.Domain.Security;
using Asisya.UnitTests.Support;
using FluentAssertions;

namespace Asisya.UnitTests.Domain;

public sealed class ProductTests
{
    private static readonly Guid Supplier = Guid.NewGuid();
    private static readonly Guid CategoryId = Guid.NewGuid();

    private static readonly ProductData Valid = TestData.Data(CategoryId, Supplier, "Servidor") with
    {
        QuantityPerUnit = "1U",
        UnitPrice = 1,
        UnitsInStock = 1,
        UnitsOnOrder = 1,
        ReorderLevel = 1
    };

    [Fact]
    public void Create_trims_texts_and_rounds_the_price_to_two_decimals()
    {
        var data = Valid with { ProductName = "  Servidor  ", QuantityPerUnit = " 1U ", UnitPrice = 10.005m, UnitsInStock = 3, ReorderLevel = 2, Discontinued = true };
        var product = Product.Create(Guid.NewGuid(), data, TestData.Now);
        product.ProductName.Should().Be("Servidor");
        product.QuantityPerUnit.Should().Be("1U");
        product.UnitPrice.Should().Be(10.01m);
        product.Discontinued.Should().BeTrue();
        product.CreatedAt.Should().Be(TestData.Now);
    }

    [Theory]
    [InlineData("", "1U", 1, 1, 1, 1, "El nombre del producto es obligatorio.")]
    [InlineData("Servidor", " ", 1, 1, 1, 1, "La cantidad por unidad es obligatoria.")]
    [InlineData("Servidor", "-1102 unidad", 1, 1, 1, 1, "La cantidad por unidad no puede ser negativa.")]
    [InlineData("Servidor", "1U", -1, 1, 1, 1, "El precio no puede ser negativo.")]
    [InlineData("Servidor", "1U", 1, -1, 1, 1, "El stock, los pedidos y el punto de reorden no pueden ser negativos.")]
    [InlineData("Servidor", "1U", 1, 1, -1, 1, "El stock, los pedidos y el punto de reorden no pueden ser negativos.")]
    [InlineData("Servidor", "1U", 1, 1, 1, -1, "El stock, los pedidos y el punto de reorden no pueden ser negativos.")]
    public void Create_rejects_invalid_values(string name, string quantity, int price, int stock, int onOrder, int reorder, string expected)
    {
        var data = Valid with { ProductName = name, QuantityPerUnit = quantity, UnitPrice = price, UnitsInStock = stock, UnitsOnOrder = onOrder, ReorderLevel = reorder };
        var act = () => Product.Create(Guid.NewGuid(), data, TestData.Now);
        act.Should().Throw<DomainException>().WithMessage(expected);
    }

    [Fact]
    public void Create_rejects_missing_identifiers_and_too_long_texts()
    {
        var create = (Guid id, Guid supplier, Guid category, string name, string quantity) =>
            Product.Create(id, Valid with { SupplierId = supplier, CategoryId = category, ProductName = name, QuantityPerUnit = quantity }, TestData.Now);
        FluentActions.Invoking(() => create(Guid.Empty, Supplier, CategoryId, "Servidor", "1U")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), Guid.Empty, CategoryId, "Servidor", "1U")).Should().Throw<DomainException>().WithMessage("El proveedor es obligatorio.");
        FluentActions.Invoking(() => create(Guid.NewGuid(), Supplier, Guid.Empty, "Servidor", "1U")).Should().Throw<DomainException>().WithMessage("La categoría es obligatoria.");
        FluentActions.Invoking(() => create(Guid.NewGuid(), Supplier, CategoryId, new string('x', Product.ProductNameMaxLength + 1), "1U")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), Supplier, CategoryId, "Servidor", new string('x', Product.QuantityPerUnitMaxLength + 1))).Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_changes_every_writable_field()
    {
        var product = TestData.Product();
        var newSupplier = Guid.NewGuid();
        var newCategory = Guid.NewGuid();
        product.Update(new ProductData
        {
            ProductName = " Nuevo ",
            SupplierId = newSupplier,
            CategoryId = newCategory,
            QuantityPerUnit = "2U",
            UnitPrice = 99.999m,
            UnitsInStock = 8,
            UnitsOnOrder = 3,
            ReorderLevel = 4,
            Discontinued = true
        });
        product.ProductName.Should().Be("Nuevo");
        product.SupplierId.Should().Be(newSupplier);
        product.CategoryId.Should().Be(newCategory);
        product.QuantityPerUnit.Should().Be("2U");
        product.UnitPrice.Should().Be(100.00m);
        product.UnitsInStock.Should().Be(8);
        product.UnitsOnOrder.Should().Be(3);
        product.ReorderLevel.Should().Be(4);
        product.Discontinued.Should().BeTrue();
    }

    [Fact]
    public void Update_keeps_the_previous_state_when_the_new_values_are_invalid()
    {
        var product = TestData.Product();
        var act = () => product.Update(Valid with { ProductName = "Nuevo", UnitPrice = -5 });
        act.Should().Throw<DomainException>();
        product.ProductName.Should().Be("ProLiant DL380");
        product.UnitPrice.Should().Be(3450m);
    }
}

public sealed class CategoryTests
{
    [Fact]
    public void Create_trims_the_name_and_defaults_the_description()
    {
        var category = Category.Create(Guid.NewGuid(), "  CLOUD ", null, TestData.Png, " image/png ", TestData.Now);
        category.Name.Should().Be("CLOUD");
        category.Description.Should().BeEmpty();
        category.PictureContentType.Should().Be("image/png");
        category.Picture.Should().Equal(TestData.Png);
        category.Products.Should().BeEmpty();
    }

    [Fact]
    public void Create_rejects_missing_data()
    {
        var create = (Guid id, string name, byte[] picture, string type) => Category.Create(id, name, "x", picture, type, TestData.Now);
        FluentActions.Invoking(() => create(Guid.Empty, "CLOUD", TestData.Png, "image/png")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), " ", TestData.Png, "image/png")).Should().Throw<DomainException>().WithMessage("El nombre de la categoría es obligatorio.");
        FluentActions.Invoking(() => create(Guid.NewGuid(), new string('x', Category.NameMaxLength + 1), TestData.Png, "image/png")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), "CLOUD", [], "image/png")).Should().Throw<DomainException>().WithMessage("La categoría debe tener una foto.");
        FluentActions.Invoking(() => create(Guid.NewGuid(), "CLOUD", TestData.Png, " ")).Should().Throw<DomainException>().WithMessage("El tipo de la foto es obligatorio.");
    }
}

public sealed class SupplierTests
{
    [Fact]
    public void Create_keeps_the_optional_contact_data()
    {
        var supplier = Supplier.Create(
            Guid.NewGuid(), " Andes Rack ", "Laura", "Bogotá", "Colombia", "Gerente", "Calle 72", "Cundinamarca", "110221", "+57 601", "+57 602", "https://andesrack.example");
        supplier.CompanyName.Should().Be("Andes Rack");
        supplier.ContactTitle.Should().Be("Gerente");
        supplier.Address.Should().Be("Calle 72");
        supplier.Region.Should().Be("Cundinamarca");
        supplier.PostalCode.Should().Be("110221");
        supplier.Phone.Should().Be("+57 601");
        supplier.Fax.Should().Be("+57 602");
        supplier.HomePage.Should().Be("https://andesrack.example");
        supplier.Products.Should().BeEmpty();
    }

    [Fact]
    public void Create_rejects_a_missing_identifier_or_name()
    {
        FluentActions.Invoking(() => Supplier.Create(Guid.Empty, "Andes", "x", "x", "x")).Should().Throw<DomainException>();
        FluentActions.Invoking(() => Supplier.Create(Guid.NewGuid(), " ", "x", "x", "x")).Should().Throw<DomainException>().WithMessage("El nombre del proveedor es obligatorio.");
    }
}

public sealed class UserAccountTests
{
    [Fact]
    public void Create_trims_the_username_and_keeps_the_role()
    {
        var user = UserAccount.Create(Guid.NewGuid(), " editor ", "hash", Roles.Editor, TestData.Now);
        user.Username.Should().Be("editor");
        user.Role.Should().Be(Roles.Editor);
        user.PasswordHash.Should().Be("hash");
    }

    [Fact]
    public void Create_rejects_invalid_accounts()
    {
        var create = (Guid id, string username, string hash, string role) => UserAccount.Create(id, username, hash, role, TestData.Now);
        FluentActions.Invoking(() => create(Guid.Empty, "admin", "hash", Roles.Admin)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), " ", "hash", Roles.Admin)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), new string('x', UserAccount.UsernameMaxLength + 1), "hash", Roles.Admin)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), "admin", " ", Roles.Admin)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => create(Guid.NewGuid(), "admin", "hash", "Superusuario")).Should().Throw<DomainException>().WithMessage("El rol 'Superusuario' no existe.");
    }

    [Theory]
    [InlineData(Roles.Admin, true)]
    [InlineData(Roles.Editor, true)]
    [InlineData(Roles.Reader, true)]
    [InlineData(Roles.Service, true)]
    [InlineData("admin", false)]
    [InlineData(null, false)]
    public void Roles_only_accept_the_known_names(string? role, bool expected) =>
        Roles.IsKnown(role).Should().Be(expected);
}

public sealed class BulkJobTests
{
    [Fact]
    public void Queue_starts_in_the_queue_with_clean_category_names()
    {
        var job = BulkJob.Queue(Guid.NewGuid(), 1000, [" SERVIDORES ", "cloud", "CLOUD", " "], " admin ", TestData.Now);
        job.Status.Should().Be(BulkJobStatus.Queued);
        job.RequestedCount.Should().Be(1000);
        job.CategoryNames.Should().Equal("SERVIDORES", "cloud");
        job.RequestedBy.Should().Be("admin");
        job.Attempts.Should().Be(0);
        job.LeaseToken.Should().BeNull();
        job.CreatedAt.Should().Be(TestData.Now);
    }

    [Fact]
    public void Queue_accepts_a_job_without_explicit_categories() =>
        BulkJob.Queue(Guid.NewGuid(), 5, null, "servicio", TestData.Now).CategoryNames.Should().BeEmpty();

    [Fact]
    public void Queue_rejects_invalid_jobs()
    {
        FluentActions.Invoking(() => BulkJob.Queue(Guid.Empty, 1, null, "admin", TestData.Now)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => BulkJob.Queue(Guid.NewGuid(), 0, null, "admin", TestData.Now)).Should().Throw<DomainException>();
        FluentActions.Invoking(() => BulkJob.Queue(Guid.NewGuid(), 1, null, " ", TestData.Now)).Should().Throw<DomainException>();
    }

    [Fact]
    public void DomainException_keeps_the_message_and_the_inner_exception()
    {
        var inner = new InvalidOperationException("causa");
        new DomainException().Message.Should().NotBeNullOrEmpty();
        new DomainException("regla").Message.Should().Be("regla");
        new DomainException("regla", inner).InnerException.Should().BeSameAs(inner);
    }
}
