using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Asisya.IntegrationTests.Support;
using FluentAssertions;

namespace Asisya.IntegrationTests;

/// <summary>
/// Entradas que antes llegaban hasta la base y volvían como un error interno: textos con caracteres que la
/// base no admite y páginas cuyo desplazamiento desborda. Ahora son un 400 con el campo señalado.
/// </summary>
public sealed class InputHardeningTests(StackFixture stack) : IntegrationTest(stack)
{
    private const string Nul = "\0";

    private static string? FirstError(JsonElement problem, string field) =>
        problem.GetProperty("errors").GetProperty(field)[0].GetString();

    [Fact]
    public async Task A_category_name_with_a_null_character_is_rejected()
    {
        var response = await Admin.PostAsJsonAsync("/Category", new { name = $"Nul{Nul}cat" });

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        FirstError(problem, "name").Should().Be("El nombre no admite caracteres de control.");
        (await Stack.ScalarAsync<long>("SELECT count(*) FROM categories")).Should().Be(0);
    }

    [Fact]
    public async Task A_category_description_accepts_line_breaks_but_not_a_null_character()
    {
        var multiline = await Admin.PostAsJsonAsync("/Category", new { name = "REDES", description = "Conmutadores\nEnrutadores\tWi-Fi" });
        var withNul = await Admin.PostAsJsonAsync("/Category", new { name = "REDES 2", description = $"Conmu{Nul}tadores" });

        multiline.StatusCode.Should().Be(HttpStatusCode.Created);
        var problem = await ReadProblemAsync(withNul, HttpStatusCode.BadRequest);
        FirstError(problem, "description").Should().StartWith("La descripción no admite caracteres de control");
    }

    [Fact]
    public async Task A_product_with_a_null_character_in_its_texts_is_rejected_on_create_and_on_update()
    {
        var (servers, _) = await CreateDefaultCategoriesAsync();
        var supplierId = await FirstSupplierIdAsync();
        var existing = await CreateProductAsync(servers.Id);
        object Body(string name, string unit) => new
        {
            productName = name,
            supplierId,
            categoryId = servers.Id,
            quantityPerUnit = unit,
            unitPrice = 10m,
            unitsInStock = 1,
            unitsOnOrder = 0,
            reorderLevel = 0,
            discontinued = false
        };

        var created = await Admin.PostAsJsonAsync("/Products", Body($"Uno nul{Nul}x", "1 unidad"));
        var updatedName = await Admin.PutAsJsonAsync($"/Products/{existing.ProductId}", Body($"Dos nul{Nul}x", "1 unidad"));
        var updatedUnit = await Admin.PutAsJsonAsync($"/Products/{existing.ProductId}", Body("Nombre válido", $"1{Nul}unidad"));

        FirstError(await ReadProblemAsync(created, HttpStatusCode.BadRequest), "productName")
            .Should().Be("El nombre no admite caracteres de control.");
        FirstError(await ReadProblemAsync(updatedName, HttpStatusCode.BadRequest), "productName")
            .Should().Be("El nombre no admite caracteres de control.");
        FirstError(await ReadProblemAsync(updatedUnit, HttpStatusCode.BadRequest), "quantityPerUnit")
            .Should().Be("La cantidad por unidad no admite caracteres de control.");
        (await CountProductsAsync()).Should().Be(1, "solo existe el producto creado al principio");
        (await ListAsync("")).Items.Should().ContainSingle().Which.ProductName.Should().Be(existing.ProductName);
    }

    [Fact]
    public async Task A_batch_with_a_null_character_points_to_the_item_and_inserts_nothing()
    {
        var (servers, _) = await CreateDefaultCategoriesAsync();
        var supplierId = await FirstSupplierIdAsync();
        object Item(string name) => new { productName = name, supplierId, categoryId = servers.Id, unitPrice = 10m, unitsInStock = 1 };

        var response = await Admin.PostAsJsonAsync(
            "/Product/batch", new { items = new[] { Item("Lote 1"), Item("Lote 2"), Item($"Lote nul{Nul}"), Item("Lote 4") } });

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        FirstError(problem, "items[2].productName").Should().Be("El nombre no admite caracteres de control.");
        (await CountProductsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task A_generation_with_a_null_character_in_a_category_name_is_rejected_before_queueing()
    {
        await CreateDefaultCategoriesAsync();

        var sync = await Admin.PostAsJsonAsync("/Product", new { count = 5, categories = new[] { $"CLOUD{Nul}" } });
        var async = await Admin.PostAsJsonAsync("/Product", new { count = 5, mode = "async", categories = new[] { "CLOUD", $"SERVI{Nul}DORES" } });

        await ReadProblemAsync(sync, HttpStatusCode.BadRequest);
        await ReadProblemAsync(async, HttpStatusCode.BadRequest);
        (await Stack.ScalarAsync<long>("SELECT count(*) FROM bulk_jobs")).Should().Be(0);
    }

    [Theory]
    [InlineData("search=abc%00def", "search", "La búsqueda no admite caracteres de control.")]
    [InlineData("search=%00%00%00", "search", "La búsqueda no admite caracteres de control.")]
    [InlineData("search=rack%0Adoble", "search", "La búsqueda no admite caracteres de control.")]
    [InlineData("categoryName=CLOUD%00", "categoryName", "El nombre de la categoría no admite caracteres de control.")]
    public async Task A_query_with_control_characters_is_rejected(string query, string field, string message)
    {
        await CreateDefaultCategoriesAsync();

        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Products?{query}"), HttpStatusCode.BadRequest);

        FirstError(problem, field).Should().Be(message);
    }

    [Fact]
    public async Task A_login_with_a_null_character_in_the_username_is_a_bad_request_not_an_error()
    {
        using var anonymous = Api.Anonymous();

        var response = await anonymous.PostAsJsonAsync("/Auth/login", new { username = $"ad{Nul}min", password = StackFixture.AdminPassword });

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        FirstError(problem, "username").Should().Be("El usuario no admite caracteres de control.");
    }

    [Theory]
    [InlineData("{\"name\":\"a\\ud800b\"}")]
    [InlineData("{\"name\":\"a\\udc00\"}")]
    public async Task Json_with_half_a_surrogate_pair_is_rejected(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await Admin.PostAsync("/Category", content);

        await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        (await Stack.ScalarAsync<long>("SELECT count(*) FROM categories")).Should().Be(0);
    }

    [Theory]
    [InlineData("application/json; charset=utf-16")]
    [InlineData("application/json; charset=latin1")]
    [InlineData("application/json;charset=")]
    [InlineData("application/json; version=")]
    [InlineData("text/plain")]
    [InlineData("application/xml")]
    public async Task A_body_that_is_not_utf8_json_is_an_unsupported_media_type(string contentType)
    {
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes("{\"name\":\"REDES\"}"));
        content.Headers.TryAddWithoutValidation("Content-Type", contentType).Should().BeTrue();

        var response = await Admin.PostAsync("/Category", content);

        var problem = await ReadProblemAsync(response, HttpStatusCode.UnsupportedMediaType);
        problem.GetProperty("detail").GetString().Should().Be("Envía el cuerpo como application/json.");
        (await Stack.ScalarAsync<long>("SELECT count(*) FROM categories")).Should().Be(0);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("application/json;charset=UTF-8")]
    [InlineData("application/json; charset=\"utf-8\"")]
    [InlineData("application/json;")]
    public async Task Json_in_utf8_is_accepted_with_or_without_declaring_the_charset(string contentType)
    {
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes("{\"name\":\"REDES ñandú\"}"));
        content.Headers.TryAddWithoutValidation("Content-Type", contentType).Should().BeTrue();

        var response = await Admin.PostAsync("/Category", content);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("%ED%A0%80abc")]
    [InlineData("abc%FFdef")]
    [InlineData("%C0%AFabc")]
    public async Task A_search_with_bytes_that_are_not_valid_text_never_fails(string search)
    {
        await CreateDefaultCategoriesAsync();
        await GenerateAsync(10);

        var response = await Admin.GetAsync($"/Products?search={search}");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(21_474_838, 100)]
    [InlineData(42_949_674, 100)]
    [InlineData(858_993_461, 5)]
    [InlineData(int.MaxValue, 2)]
    [InlineData(int.MaxValue, 100)]
    public async Task A_page_whose_offset_would_overflow_is_rejected(int page, int pageSize)
    {
        await CreateDefaultCategoriesAsync();
        await GenerateAsync(25);

        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Products?page={page}&pageSize={pageSize}"), HttpStatusCode.BadRequest);

        FirstError(problem, "page").Should().Be("La página pedida supera el máximo admitido para ese tamaño de página.");
    }

    [Theory]
    [InlineData(21_474_837, 100)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(1_073_741_824, 2)]
    public async Task The_last_addressable_pages_are_empty_and_keep_the_total(int page, int pageSize)
    {
        await CreateDefaultCategoriesAsync();
        await GenerateAsync(25);

        var result = await ListAsync($"?page={page}&pageSize={pageSize}");

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(25);
        result.Page.Should().Be(page);
    }
}
