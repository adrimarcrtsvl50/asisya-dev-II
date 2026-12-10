using System.Text;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.UnitTests.Support;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;

namespace Asisya.UnitTests.Application;

public sealed class ProductQueryTests
{
    private static readonly string[] KnownSortFields =
        ["createdAt", "name", "price", "stock", "productName", "unitPrice", "unitsInStock", " Price "];

    [Fact]
    public void Normalize_trims_texts_and_restores_the_default_sort()
    {
        var query = new ProductQuery { Search = "  rack  ", CategoryName = " CLOUD ", SortBy = "  " }.Normalize();

        query.Search.Should().Be("rack");
        query.CategoryName.Should().Be("CLOUD");
        query.SortBy.Should().Be(ProductQuery.DefaultSort);
    }

    [Fact]
    public void Normalize_turns_blank_texts_into_null()
    {
        var query = new ProductQuery { Search = " ", CategoryName = "" }.Normalize();

        query.Search.Should().BeNull();
        query.CategoryName.Should().BeNull();
        query.IsCacheable.Should().BeTrue();
    }

    [Theory]
    [InlineData("createdAt", ProductSortField.CreatedAt)]
    [InlineData("NAME", ProductSortField.Name)]
    [InlineData("productName", ProductSortField.Name)]
    [InlineData("price", ProductSortField.Price)]
    [InlineData("unitPrice", ProductSortField.Price)]
    [InlineData("stock", ProductSortField.Stock)]
    [InlineData("unitsInStock", ProductSortField.Stock)]
    public void ResolveSort_understands_every_alias(string sortBy, ProductSortField expected)
    {
        ProductQuery.IsKnownSort(sortBy).Should().BeTrue();
        new ProductQuery { SortBy = sortBy }.ResolveSort().Should().Be(expected);
    }

    [Theory]
    [InlineData("foo")]
    [InlineData("")]
    [InlineData(null)]
    public void IsKnownSort_rejects_unknown_fields(string? sortBy) =>
        ProductQuery.IsKnownSort(sortBy).Should().BeFalse();

    [Fact]
    public void A_query_with_free_text_is_not_cacheable() =>
        new ProductQuery { Search = "atlas" }.IsCacheable.Should().BeFalse();

    [Fact]
    public void CacheKey_changes_with_every_filter_and_ignores_category_casing()
    {
        var categoryId = Guid.NewGuid();
        var keys = new[]
        {
            new ProductQuery().CacheKey(),
            new ProductQuery { Page = 2 }.CacheKey(),
            new ProductQuery { PageSize = 50 }.CacheKey(),
            new ProductQuery { CategoryId = categoryId }.CacheKey(),
            new ProductQuery { CategoryName = "CLOUD" }.CacheKey(),
            new ProductQuery { MinPrice = 10.5m }.CacheKey(),
            new ProductQuery { MaxPrice = 10.5m }.CacheKey(),
            new ProductQuery { MinStock = 3 }.CacheKey(),
            new ProductQuery { MaxStock = 3 }.CacheKey(),
            new ProductQuery { Discontinued = true }.CacheKey(),
            new ProductQuery { SortBy = "price" }.CacheKey(),
            new ProductQuery { Descending = false }.CacheKey()
        };

        keys.Should().OnlyHaveUniqueItems();
        new ProductQuery { CategoryName = "cloud" }.CacheKey().Should().Be(new ProductQuery { CategoryName = "CLOUD" }.CacheKey());
        new ProductQuery { SortBy = "unitPrice" }.CacheKey().Should().Be(new ProductQuery { SortBy = "price" }.CacheKey());
        KnownSortFields.Should().OnlyContain(field => ProductQuery.IsKnownSort(field));
    }
}

public sealed class PictureTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00];
    private static readonly byte[] Gif = Encoding.ASCII.GetBytes("GIF89a....");
    private static readonly byte[] Webp = Encoding.ASCII.GetBytes("RIFF....WEBPVP8 ");
    private static readonly byte[] Svg = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><SVG xmlns=\"http://www.w3.org/2000/svg\"/>");

    [Fact]
    public void Inspector_recognises_each_allowed_format()
    {
        PictureInspector.MatchesContent(TestData.Png, "image/png").Should().BeTrue();
        PictureInspector.MatchesContent(Jpeg, "IMAGE/JPEG").Should().BeTrue();
        PictureInspector.MatchesContent(Gif, "image/gif").Should().BeTrue();
        PictureInspector.MatchesContent(Webp, "image/webp").Should().BeTrue();
        PictureInspector.MatchesContent(Svg, " image/svg+xml ").Should().BeTrue();
    }

    [Fact]
    public void Inspector_rejects_content_that_does_not_match_the_declared_type()
    {
        PictureInspector.MatchesContent(Jpeg, "image/png").Should().BeFalse();
        PictureInspector.MatchesContent(TestData.Png, "image/svg+xml").Should().BeFalse();
        PictureInspector.MatchesContent(TestData.Png, "text/html").Should().BeFalse();
        PictureInspector.MatchesContent(TestData.Png, null).Should().BeFalse();
        PictureInspector.MatchesContent([], "image/png").Should().BeFalse();
        PictureInspector.MatchesContent(Encoding.ASCII.GetBytes("RIFF"), "image/webp").Should().BeFalse();
    }

    [Theory]
    [InlineData("image/png", true)]
    [InlineData(" IMAGE/SVG+XML ", true)]
    [InlineData("text/html", false)]
    [InlineData(null, false)]
    public void Inspector_only_allows_image_types(string? contentType, bool expected) =>
        PictureInspector.IsAllowedContentType(contentType).Should().Be(expected);

    [Theory]
    [InlineData("servidores", "SERVIDORES")]
    [InlineData(" CLOUD ", "CLOUD")]
    [InlineData("Redes", "CATEGORIA")]
    public void Default_picture_depends_on_the_category_name(string name, string expectedText)
    {
        var picture = CategoryPictures.DefaultFor(name);

        picture.ContentType.Should().Be("image/svg+xml");
        Encoding.UTF8.GetString(picture.Content).Should().Contain(expectedText);
        PictureInspector.MatchesContent(picture.Content, picture.ContentType).Should().BeTrue();
    }

    [Fact]
    public void Data_uri_embeds_the_picture_and_is_empty_without_one()
    {
        CategoryPictures.ToDataUri(new CategoryPicture(TestData.Png, "image/png"))
            .Should().Be($"data:image/png;base64,{Convert.ToBase64String(TestData.Png)}");
        CategoryPictures.ToDataUri(null).Should().BeEmpty();
        CategoryPictures.ToDataUri(new CategoryPicture([], "image/png")).Should().BeEmpty();
    }

    [Fact]
    public void Picture_url_points_to_the_category_resource()
    {
        var id = Guid.NewGuid();

        CategoryPictures.UrlFor(id).Should().Be($"/Category/{id}/picture");
    }
}

public sealed class RandomProductFactoryTests
{
    private static readonly IReadOnlyList<CategorySummary> Categories = [TestData.Summary("SERVIDORES"), TestData.Summary("CLOUD")];
    private static readonly IReadOnlyList<Guid> Suppliers = [Guid.NewGuid(), Guid.NewGuid()];

    [Fact]
    public void Generate_spreads_products_evenly_across_categories_and_suppliers()
    {
        var products = RandomProductFactory.Generate(1000, Categories, Suppliers, TestData.Now).ToList();

        products.Should().HaveCount(1000);
        products.Count(product => product.CategoryId == Categories[0].Id).Should().Be(500);
        products.Count(product => product.CategoryId == Categories[1].Id).Should().Be(500);
        products.Count(product => product.SupplierId == Suppliers[0]).Should().Be(500);
        products.Select(product => product.Id).Should().OnlyHaveUniqueItems();
        products.Select(product => product.ProductName).Should().OnlyHaveUniqueItems();
        products.Select(product => product.CreatedAt).Should().OnlyHaveUniqueItems().And.BeInAscendingOrder();
        products.Should().OnlyContain(product => product.UnitPrice >= 0 && product.UnitsInStock >= 0);
    }

    [Fact]
    public void Generate_is_lazy_and_creates_products_only_when_enumerated()
    {
        var sequence = RandomProductFactory.Generate(100_000, Categories, Suppliers, TestData.Now);

        sequence.Take(3).Should().HaveCount(3);
    }

    [Fact]
    public void Create_uses_the_vocabulary_of_the_category()
    {
        var cloud = RandomProductFactory.Create(Categories[1], Suppliers[0], 0, TestData.Now);
        var server = RandomProductFactory.Create(Categories[0], Suppliers[0], 0, TestData.Now);

        cloud.QuantityPerUnit.Should().Be("1 instancia / hora");
        cloud.UnitPrice.Should().BeInRange(15m, 495m);
        cloud.Discontinued.Should().BeTrue("la secuencia 0 es múltiplo de 17");
        server.QuantityPerUnit.Should().Be("1U rack");
        server.UnitPrice.Should().BeInRange(800m, 12_800m);
    }

    [Fact]
    public void Generate_validates_its_arguments_before_enumerating()
    {
        FluentActions.Invoking(() => RandomProductFactory.Generate(-1, Categories, Suppliers, TestData.Now)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => RandomProductFactory.Generate(1, [], Suppliers, TestData.Now)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => RandomProductFactory.Generate(1, Categories, [], TestData.Now)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => RandomProductFactory.Generate(1, null!, Suppliers, TestData.Now)).Should().Throw<ArgumentNullException>();
    }
}

public sealed class MapperTests
{
    [Fact]
    public void Category_maps_from_the_entity_and_from_the_summary()
    {
        var entity = TestData.Category("CLOUD");
        var summary = TestData.Summary("CLOUD");

        var fromEntity = CategoryMapper.ToDto(entity);
        var fromSummary = CategoryMapper.ToDto(summary);

        fromEntity.Should().BeEquivalentTo(new CategoryDto(
            entity.Id, "CLOUD", "Descripción", true, "image/svg+xml", $"/Category/{entity.Id}/picture", TestData.Now));
        fromSummary.Id.Should().Be(summary.Id);
        fromSummary.PictureUrl.Should().Be($"/Category/{summary.Id}/picture");
        fromSummary.HasPicture.Should().BeTrue();
    }

    [Fact]
    public void Product_list_item_copies_the_read_model()
    {
        var model = TestData.ReadModel();

        var dto = ProductMapper.ToListItem(model);

        dto.Should().BeEquivalentTo(new ProductListItemDto(
            model.Id, "ProLiant DL380", model.SupplierId, "Andes Rack", model.CategoryId, "SERVIDORES", "1U rack", 3450m, 25, 2, 5, false, TestData.Now));
    }

    [Fact]
    public void Product_detail_embeds_the_category_picture_once()
    {
        var model = TestData.ReadModel(version: 42);

        var dto = ProductMapper.ToDetail(model, new CategoryPicture(TestData.Png, "image/png"));

        dto.ProductId.Should().Be(model.Id);
        dto.CategoryPicture.Should().StartWith("data:image/png;base64,");
        dto.CategoryPictureUrl.Should().Be($"/Category/{model.CategoryId}/picture");
        dto.CategoryDescription.Should().Be("Servidores rack y torre");
        dto.Version.Should().Be(42u);
    }

    [Fact]
    public void Product_detail_without_picture_leaves_the_data_uri_empty() =>
        ProductMapper.ToDetail(TestData.ReadModel(), null).CategoryPicture.Should().BeEmpty();

    [Fact]
    public void Product_entity_uses_the_default_quantity_when_it_is_missing()
    {
        var request = TestData.CreateRequest() with { QuantityPerUnit = " " };
        var id = Guid.NewGuid();

        var product = ProductMapper.ToEntity(request, id, TestData.Now);

        product.Id.Should().Be(id);
        product.QuantityPerUnit.Should().Be(CatalogRules.DefaultQuantityPerUnit);
        product.ProductName.Should().Be("Rack de borde");
        product.CreatedAt.Should().Be(TestData.Now);
    }

    [Fact]
    public void Supplier_maps_every_field()
    {
        var supplier = Supplier.Create(Guid.NewGuid(), "Andes Rack", "Laura", "Bogotá", "Colombia", "Gerente", "Calle 72", "Cundinamarca", "110221", "601", "602", "https://x.example");

        SupplierMapper.ToDto(supplier).Should().BeEquivalentTo(new SupplierDto(
            supplier.Id, "Andes Rack", "Laura", "Bogotá", "Colombia", "Gerente", "Calle 72", "Cundinamarca", "110221", "601", "602", "https://x.example"));
    }

    [Fact]
    public void Bulk_job_maps_its_state()
    {
        var job = BulkJob.Queue(Guid.NewGuid(), 250, ["CLOUD"], "servicio", TestData.Now);

        var dto = BulkJobMapper.ToDto(job);

        dto.Id.Should().Be(job.Id);
        dto.Status.Should().Be(nameof(BulkJobStatus.Queued));
        dto.RequestedCount.Should().Be(250);
        dto.Categories.Should().Equal("CLOUD");
        dto.RequestedBy.Should().Be("servicio");
        dto.CreatedAt.Should().Be(TestData.Now);
        dto.FinishedAt.Should().BeNull();
    }

    [Fact]
    public void Paged_result_computes_the_number_of_pages()
    {
        new PagedResultDto<int> { Items = [], PageSize = 10, TotalCount = 95 }.TotalPages.Should().Be(10);
        new PagedResultDto<int> { Items = [], PageSize = 10, TotalCount = 0 }.TotalPages.Should().Be(0);
        new PagedResultDto<int> { Items = [], PageSize = 0, TotalCount = 5 }.TotalPages.Should().Be(0);
    }
}

public sealed class ApplicationExceptionTests
{
    [Fact]
    public void Validation_exception_groups_messages_by_camel_case_path()
    {
        var result = new ValidationResult(
        [
            new ValidationFailure("ProductName", "El nombre es obligatorio."),
            new ValidationFailure("ProductName", "El nombre es obligatorio."),
            new ValidationFailure("Items[3].UnitPrice", "El precio no puede ser negativo.")
        ]);

        var exception = new ValidationFailedException(result);

        exception.Errors.Should().ContainKey("productName").WhoseValue.Should().Equal("El nombre es obligatorio.");
        exception.Errors.Should().ContainKey("items[3].unitPrice");
        exception.Message.Should().Be("La solicitud no es válida.");
    }

    [Fact]
    public void Validation_exception_for_a_single_field_carries_its_message()
    {
        var exception = new ValidationFailedException("CategoryId", "La categoría no existe.");

        exception.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new KeyValuePair<string, string[]>("categoryId", ["La categoría no existe."]));
    }

    [Theory]
    [InlineData("ProductName", "productName")]
    [InlineData("Items[0].CategoryId", "items[0].categoryId")]
    [InlineData("already", "already")]
    [InlineData("", "")]
    public void Paths_are_converted_to_camel_case(string path, string expected) =>
        ValidationFailedException.ToCamelCasePath(path).Should().Be(expected);

    [Fact]
    public void Standard_constructors_keep_message_and_inner_exception()
    {
        var inner = new InvalidOperationException("causa");

        new ValidationFailedException().Errors.Should().BeEmpty();
        new ValidationFailedException("mensaje", inner).InnerException.Should().BeSameAs(inner);
        new NotFoundException().Message.Should().NotBeNullOrEmpty();
        new NotFoundException("no está", inner).InnerException.Should().BeSameAs(inner);
        new ConflictException().Message.Should().NotBeNullOrEmpty();
        new ConflictException("choque", inner).InnerException.Should().BeSameAs(inner);
        new PreconditionFailedException().Message.Should().NotBeNullOrEmpty();
        new PreconditionFailedException("cambió", inner).InnerException.Should().BeSameAs(inner);
        new UnauthorizedAppException().Message.Should().NotBeNullOrEmpty();
        new UnauthorizedAppException("no", inner).InnerException.Should().BeSameAs(inner);
    }

    [Fact]
    public async Task EnsureValid_throws_only_when_the_instance_is_invalid()
    {
        var validator = new InlineValidator<LoginRequest>();
        validator.RuleFor(request => request.Username).NotEmpty().WithMessage("El usuario es obligatorio.");

        await validator.EnsureValidAsync(new LoginRequest { Username = "admin" }, CancellationToken.None);
        var act = () => validator.EnsureValidAsync(new LoginRequest(), CancellationToken.None);

        (await act.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("username");
    }
}
