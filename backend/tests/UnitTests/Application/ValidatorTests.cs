using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Validation;
using Asisya.UnitTests.Support;
using FluentAssertions;
using FluentValidation;

namespace Asisya.UnitTests.Application;

public sealed class ValidatorTests
{
    private static readonly LoginRequestValidator Logins = new();
    private static readonly CreateCategoryRequestValidator Categories = new();
    private static readonly CreateProductRequestValidator Creates = new();
    private static readonly UpdateProductRequestValidator Updates = new();
    private static readonly GenerateProductsRequestValidator Generations = new();
    private static readonly CreateProductsBatchRequestValidator Batches = new();
    private static readonly ProductQueryValidator Queries = new();

    private static IEnumerable<string> Errors<T>(IValidator<T> validator, T instance) =>
        validator.Validate(instance).Errors.Select(error => error.ErrorMessage);

    private static CreateCategoryRequestDto Picture(string base64, string contentType) =>
        new() { Name = "REDES", PictureBase64 = base64, PictureContentType = contentType };

    [Fact]
    public void Login_requires_username_and_password()
    {
        Errors(Logins, new LoginRequest()).Should().BeEquivalentTo("El usuario es obligatorio.", "La contraseña es obligatoria.");
        Errors(Logins, new LoginRequest { Username = new string('u', 81), Password = new string('p', 101) }).Should().HaveCount(2);
        Errors(Logins, new LoginRequest { Username = "admin", Password = "Admin123!" }).Should().BeEmpty();
    }

    [Fact]
    public void Category_requires_a_name_and_limits_the_texts()
    {
        Errors(Categories, new CreateCategoryRequestDto()).Should().Contain("El nombre es obligatorio.");
        Errors(Categories, new CreateCategoryRequestDto { Name = new string('n', 101) }).Should().Contain("El nombre admite hasta 100 caracteres.");
        Errors(Categories, new CreateCategoryRequestDto { Name = "CLOUD", Description = new string('d', 501) }).Should().Contain("La descripción admite hasta 500 caracteres.");
        Errors(Categories, new CreateCategoryRequestDto { Name = "CLOUD", Description = "Servicios" }).Should().BeEmpty();
    }

    [Fact]
    public void Category_accepts_an_uploaded_picture_of_an_allowed_type() =>
        Errors(Categories, Picture(Convert.ToBase64String(TestData.Png), "image/png")).Should().BeEmpty();

    [Fact]
    public void Category_rejects_a_picture_that_is_not_base64() =>
        Errors(Categories, Picture("###", "image/png")).Should().Contain("La foto debe enviarse en base64 válido.");

    [Fact]
    public void Category_rejects_a_picture_with_a_type_that_is_not_an_image() =>
        Errors(Categories, Picture(Convert.ToBase64String(TestData.Png), "text/html")).Should().ContainSingle()
            .Which.Should().StartWith("El tipo de la foto debe ser uno de:");

    [Fact]
    public void Category_rejects_content_that_does_not_match_the_declared_type() =>
        Errors(Categories, Picture(Convert.ToBase64String("<html></html>"u8.ToArray()), "image/png"))
            .Should().Contain("El contenido de la foto no corresponde al tipo indicado.");

    [Fact]
    public void Category_rejects_a_picture_over_the_size_limit()
    {
        var tooBig = new byte[CatalogRules.MaxPictureBytes + 1];
        TestData.Png.CopyTo(tooBig, 0);
        var huge = new string('A', CatalogRules.MaxPictureBytes * 2);
        Errors(Categories, Picture(Convert.ToBase64String(tooBig), "image/png")).Should().Contain("La foto no puede superar 150 KB.");
        Errors(Categories, Picture(huge, "image/png")).Should().Contain("La foto no puede superar 150 KB.");
    }

    [Fact]
    public void Product_write_request_reports_every_broken_rule() =>
        Errors(Creates, new CreateProductRequestDto
        {
            ProductName = "x",
            QuantityPerUnit = new string('q', 101),
            UnitPrice = -1,
            UnitsInStock = -1,
            UnitsOnOrder = -1,
            ReorderLevel = -1
        }).Should().BeEquivalentTo(
            "El nombre debe tener al menos 2 caracteres.",
            "La cantidad por unidad admite hasta 100 caracteres.",
            "El precio no puede ser negativo.",
            "El stock no puede ser negativo.",
            "Las unidades pedidas no pueden ser negativas.",
            "El punto de reorden no puede ser negativo.",
            "La categoría es obligatoria.",
            "El proveedor es obligatorio.");

    [Fact]
    public void Product_write_request_accepts_valid_data_for_create_and_update()
    {
        Errors(Creates, TestData.CreateRequest()).Should().BeEmpty();
        Errors(Updates, TestData.UpdateRequest()).Should().BeEmpty();
        Errors(Updates, TestData.UpdateRequest() with { ProductName = "" }).Should().Contain("El nombre es obligatorio.");
        Errors(Creates, TestData.CreateRequest() with { QuantityPerUnit = "-1102 unidad" })
            .Should().Contain("La cantidad por unidad no puede ser negativa.");
        Errors(Creates, TestData.CreateRequest() with { ProductName = new string('n', 201), UnitPrice = 99_999_999_999_999m })
            .Should().BeEquivalentTo("El nombre admite hasta 200 caracteres.", "El precio supera el máximo permitido.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(CatalogRules.MaxBulkQuantity + 1)]
    public void Generation_rejects_counts_outside_the_limits(int count) =>
        Errors(Generations, new GenerateProductsRequestDto { Count = count })
            .Should().Contain($"La cantidad debe estar entre 1 y {CatalogRules.MaxBulkQuantity}.");

    [Fact]
    public void Generation_validates_mode_and_categories()
    {
        Errors(Generations, new GenerateProductsRequestDto { Count = 10, Mode = "batch" }).Should().Contain("El modo debe ser sync o async.");
        Errors(Generations, new GenerateProductsRequestDto { Count = 10, Categories = [] }).Should().ContainSingle();
        Errors(Generations, new GenerateProductsRequestDto { Count = 10, Categories = ["CLOUD", " "] }).Should().ContainSingle();
        Errors(Generations, new GenerateProductsRequestDto { Count = 10, Categories = Enumerable.Repeat("X", 21).ToList() }).Should().ContainSingle();
        Errors(Generations, new GenerateProductsRequestDto { Count = CatalogRules.MaxBulkQuantity, Mode = "ASYNC", Categories = ["SERVIDORES", "CLOUD"] }).Should().BeEmpty();
    }

    [Fact]
    public void Batch_requires_between_one_and_the_maximum_number_of_items()
    {
        var tooMany = Enumerable.Repeat(TestData.CreateRequest(), CatalogRules.MaxBatchItems + 1).ToList();
        Errors(Batches, new CreateProductsBatchRequestDto()).Should().Contain($"El lote debe tener entre 1 y {CatalogRules.MaxBatchItems} productos.");
        Errors(Batches, new CreateProductsBatchRequestDto { Items = tooMany }).Should().Contain($"El lote debe tener entre 1 y {CatalogRules.MaxBatchItems} productos.");
        Errors(Batches, new CreateProductsBatchRequestDto { Items = [TestData.CreateRequest()] }).Should().BeEmpty();
    }

    [Fact]
    public void Batch_points_to_the_item_that_fails()
    {
        var failure = Batches.Validate(new CreateProductsBatchRequestDto
        {
            Items = [TestData.CreateRequest(), TestData.CreateRequest() with { UnitPrice = -1 }]
        }).Errors.Should().ContainSingle().Subject;
        failure.PropertyName.Should().Be("Items[1].UnitPrice");
        failure.ErrorMessage.Should().Be("El precio no puede ser negativo.");
    }

    [Fact]
    public void Query_accepts_the_defaults() =>
        Errors(Queries, new ProductQuery()).Should().BeEmpty();

    [Fact]
    public void Query_rejects_values_out_of_range() =>
        Errors(Queries, new ProductQuery
        {
            Page = 0,
            PageSize = 101,
            SortBy = "foo",
            Search = new string('s', 101),
            CategoryName = new string('c', 101),
            MinPrice = -1,
            MinStock = -1
        }).Should().BeEquivalentTo(
            "La página debe ser 1 o mayor.",
            "El tamaño de página debe estar entre 1 y 100.",
            "El orden debe ser uno de: createdAt, name, price, stock.",
            "La búsqueda admite hasta 100 caracteres.",
            "El nombre de la categoría admite hasta 100 caracteres.",
            "El precio mínimo no puede ser negativo.",
            "El stock mínimo no puede ser negativo.");

    [Fact]
    public void Query_rejects_inverted_ranges_and_negative_maximums()
    {
        Errors(Queries, new ProductQuery { MinPrice = 20, MaxPrice = 10 }).Should().Equal("El precio máximo no puede ser menor que el mínimo.");
        Errors(Queries, new ProductQuery { MinStock = 20, MaxStock = 10 }).Should().Equal("El stock máximo no puede ser menor que el mínimo.");
        Errors(Queries, new ProductQuery { MaxPrice = -1 }).Should().Equal("El precio máximo no puede ser negativo.");
        Errors(Queries, new ProductQuery { MaxStock = -1 }).Should().Equal("El stock máximo no puede ser negativo.");
        Errors(Queries, new ProductQuery { PageSize = 0 }).Should().Equal("El tamaño de página debe estar entre 1 y 100.");
        Errors(Queries, new ProductQuery { MinPrice = 10, MaxPrice = 10, MinStock = 0, MaxStock = 0 }).Should().BeEmpty();
    }

    [Theory]
    [InlineData("a")]
    [InlineData("zq")]
    [InlineData("1U")]
    [InlineData("a-b")]
    [InlineData("ab cd")]
    [InlineData("%%%")]
    [InlineData("___")]
    public void Query_rejects_a_search_the_text_index_cannot_serve(string search) =>
        Errors(Queries, new ProductQuery { Search = search }).Should().Equal("La búsqueda debe incluir al menos 3 letras o números seguidos.");

    [Theory]
    [InlineData("rack")]
    [InlineData("1U rack")]
    [InlineData("bogota-99996")]
    [InlineData("R740")]
    [InlineData("año")]
    [InlineData("100%")]
    [InlineData("_ssd_")]
    public void Query_accepts_a_search_with_three_letters_or_digits_in_a_row(string search) =>
        Errors(Queries, new ProductQuery { Search = search }).Should().BeEmpty();

    [Fact]
    public void Query_accepts_a_missing_or_blank_search()
    {
        Errors(Queries, new ProductQuery { Search = null }).Should().BeEmpty();
        Errors(Queries, new ProductQuery { Search = "   " }).Should().BeEmpty("un texto en blanco equivale a no buscar");
    }
}
