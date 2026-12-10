using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Validation;
using Asisya.UnitTests.Support;
using FluentAssertions;
using FluentValidation;

namespace Asisya.UnitTests.Application;

/// <summary>
/// Textos que la base no puede guardar (U+0000) o que no tienen sentido en un nombre (caracteres de control),
/// y páginas cuyo desplazamiento no cabe en un entero: todo se rechaza en la validación, antes de llegar a la base.
/// </summary>
public sealed class TextAndPagingRulesTests
{
    // Los casos con caracteres de control van en un arreglo y no en [InlineData]: así no acaban en el nombre de la prueba.
    private static readonly string[] ControlSamples =
    [
        "Nul\0cat",
        "\0",
        "dos\nlíneas",
        "retorno\rde carro",
        "con\ttabulador",
        "escape\u001b[0m",
        "borrar\u007f",
        "control c1\u0085"
    ];

    private static IEnumerable<string> Errors<T>(IValidator<T> validator, T instance) =>
        validator.Validate(instance).Errors.Select(error => error.ErrorMessage);

    [Theory]
    [InlineData("Servidor R740")]
    [InlineData("Ñandú 100% _ok_ \\ barra")]
    [InlineData("日本語 при ١٢٣")]
    [InlineData("Rack 😀 42U")]
    [InlineData("")]
    [InlineData(null)]
    public void A_single_line_accepts_ordinary_text_in_any_language(string? text)
    {
        TextRules.IsSingleLine(text).Should().BeTrue();
        TextRules.IsFreeText(text).Should().BeTrue();
    }

    [Fact]
    public void A_single_line_rejects_every_control_character()
    {
        foreach (var sample in ControlSamples)
        {
            TextRules.IsSingleLine(sample).Should().BeFalse($"«{Describe(sample)}» lleva un carácter de control");
        }
    }

    [Fact]
    public void Free_text_accepts_line_breaks_and_tabs_but_no_other_control_character()
    {
        TextRules.IsFreeText("Primera línea\r\nSegunda línea\n\tcon sangría").Should().BeTrue();

        TextRules.IsFreeText("Nul\0cat").Should().BeFalse();
        TextRules.IsFreeText("escape\u001b[0m").Should().BeFalse();
        TextRules.IsFreeText("borrar\u007f").Should().BeFalse();
    }

    [Fact]
    public void Half_of_a_surrogate_pair_is_rejected()
    {
        var high = new string(['a', '\ud83d', 'b']);
        var low = new string(['a', '\ude00', 'b']);
        var reversed = new string(['\ude00', '\ud83d']);
        var trailingHigh = new string(['a', '\ud83d']);

        foreach (var text in new[] { high, low, reversed, trailingHigh })
        {
            TextRules.IsSingleLine(text).Should().BeFalse();
            TextRules.IsFreeText(text).Should().BeFalse();
        }
    }

    [Fact]
    public void Login_rejects_a_username_with_control_characters()
    {
        var validator = new LoginRequestValidator();

        Errors(validator, new LoginRequest { Username = "ad\0min", Password = "Admin123!" })
            .Should().Equal("El usuario no admite caracteres de control.");
    }

    [Fact]
    public void Category_rejects_control_characters_in_the_name_and_in_the_description()
    {
        var validator = new CreateCategoryRequestValidator();

        foreach (var sample in ControlSamples)
        {
            Errors(validator, new CreateCategoryRequestDto { Name = sample })
                .Should().Contain("El nombre no admite caracteres de control.", $"nombre «{Describe(sample)}»");
        }

        Errors(validator, new CreateCategoryRequestDto { Name = "REDES", Description = "Equipos\0de red" })
            .Should().Equal("La descripción no admite caracteres de control, salvo saltos de línea y tabuladores.");
        Errors(validator, new CreateCategoryRequestDto { Name = "REDES", Description = "Equipos de red:\n- conmutadores\n- enrutadores" })
            .Should().BeEmpty();
    }

    [Fact]
    public void Product_rejects_control_characters_in_its_texts()
    {
        var validator = new CreateProductRequestValidator();
        var valid = TestData.CreateRequest();

        Errors(validator, valid with { ProductName = "Uno nul\0x" })
            .Should().Equal("El nombre no admite caracteres de control.");
        Errors(validator, valid with { QuantityPerUnit = "1\0unidad" })
            .Should().Equal("La cantidad por unidad no admite caracteres de control.");
        Errors(new UpdateProductRequestValidator(), TestData.UpdateRequest() with { ProductName = "dos\nlíneas" })
            .Should().Equal("El nombre no admite caracteres de control.");
    }

    [Fact]
    public void Batch_points_to_the_item_with_control_characters()
    {
        var request = new CreateProductsBatchRequestDto
        {
            Items = [TestData.CreateRequest(), TestData.CreateRequest() with { ProductName = "Lote nul\0" }]
        };

        var failure = new CreateProductsBatchRequestValidator().Validate(request).Errors.Should().ContainSingle().Subject;

        failure.PropertyName.Should().Be("Items[1].ProductName");
        failure.ErrorMessage.Should().Be("El nombre no admite caracteres de control.");
    }

    [Fact]
    public void Generation_rejects_category_names_with_control_characters()
    {
        var validator = new GenerateProductsRequestValidator();

        Errors(validator, new GenerateProductsRequestDto { Count = 10, Categories = ["CLOUD", "SERVI\0DORES"] })
            .Should().ContainSingle().Which.Should().StartWith("Indica entre 1 y");
        Errors(validator, new GenerateProductsRequestDto { Count = 10, Categories = ["CLOUD", "SERVIDORES"] })
            .Should().BeEmpty();
    }

    [Fact]
    public void Query_rejects_control_characters_in_the_search_and_in_the_category_name()
    {
        var validator = new ProductQueryValidator();

        Errors(validator, new ProductQuery { Search = "abc\0def" })
            .Should().Equal("La búsqueda no admite caracteres de control.");
        Errors(validator, new ProductQuery { CategoryName = "CLOUD\0" })
            .Should().Equal("El nombre de la categoría no admite caracteres de control.");
    }

    [Theory]
    [InlineData(1, 1, 0L)]
    [InlineData(3, 20, 40L)]
    [InlineData(21_474_837, 100, 2_147_483_600L)]
    [InlineData(int.MaxValue, 1, 2_147_483_646L)]
    [InlineData(int.MaxValue, 100, 214_748_364_600L)]
    public void The_offset_is_computed_without_overflowing(int page, int pageSize, long expected) =>
        new ProductQuery { Page = page, PageSize = pageSize }.Offset.Should().Be(expected);

    [Theory]
    [InlineData(1, 100)]
    [InlineData(21_474_837, 100)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(1_073_741_824, 2)]
    public void Query_accepts_the_last_pages_the_database_can_address(int page, int pageSize) =>
        Errors(new ProductQueryValidator(), new ProductQuery { Page = page, PageSize = pageSize }).Should().BeEmpty();

    [Theory]
    [InlineData(21_474_838, 100)]
    [InlineData(42_949_674, 100)]
    [InlineData(858_993_461, 5)]
    [InlineData(int.MaxValue, 2)]
    [InlineData(int.MaxValue, 100)]
    public void Query_rejects_a_page_whose_offset_does_not_fit(int page, int pageSize) =>
        Errors(new ProductQueryValidator(), new ProductQuery { Page = page, PageSize = pageSize })
            .Should().Equal("La página pedida supera el máximo admitido para ese tamaño de página.");

    [Fact]
    public void An_invalid_page_or_page_size_is_reported_once()
    {
        var validator = new ProductQueryValidator();

        Errors(validator, new ProductQuery { Page = 0 }).Should().Equal("La página debe ser 1 o mayor.");
        Errors(validator, new ProductQuery { Page = int.MaxValue, PageSize = 101 })
            .Should().Equal("El tamaño de página debe estar entre 1 y 100.");
    }

    private static string Describe(string text) =>
        string.Concat(text.Select(character => char.IsControl(character) ? $"\\u{(int)character:x4}" : character.ToString()));
}
