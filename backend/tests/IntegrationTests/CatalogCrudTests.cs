using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Asisya.Application.Dtos;
using Asisya.IntegrationTests.Support;
using FluentAssertions;

namespace Asisya.IntegrationTests;

public sealed class CategoryTests(StackFixture stack) : IntegrationTest(stack)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x10, 0x20, 0x30];

    [Fact]
    public async Task Create_returns_the_category_and_a_location_that_resolves()
    {
        var response = await Admin.PostAsJsonAsync("/Category", new { name = " SERVIDORES ", description = "Infraestructura física" });
        var created = await ReadAsync<CategoryDto>(response, HttpStatusCode.Created);

        created.Name.Should().Be("SERVIDORES");
        created.HasPicture.Should().BeTrue();
        created.PictureContentType.Should().Be("image/svg+xml");
        response.Headers.Location!.OriginalString.Should().Be($"/Category/{created.Id}");

        var fetched = await ReadAsync<CategoryDto>(await Admin.GetAsync(response.Headers.Location));
        fetched.Should().BeEquivalentTo(created, options => options.Excluding(category => category.CreatedAt));
    }

    [Theory]
    [InlineData("SERVIDORES")]
    [InlineData("servidores")]
    [InlineData("  Servidores  ")]
    public async Task Create_rejects_a_name_that_already_exists_ignoring_case(string duplicate)
    {
        await CreateCategoryAsync("SERVIDORES");

        var response = await Admin.PostAsJsonAsync("/Category", new { name = duplicate });

        var problem = await ReadProblemAsync(response, HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString().Should().Contain("ya existe");
    }

    [Fact]
    public async Task A_name_with_wildcard_characters_only_collides_with_itself()
    {
        await CreateCategoryAsync("EDGE_1");

        await ReadProblemAsync(await Admin.PostAsJsonAsync("/Category", new { name = "edge_1" }), HttpStatusCode.Conflict);
        (await Admin.PostAsJsonAsync("/Category", new { name = "EDGEX1" })).StatusCode
            .Should().Be(HttpStatusCode.Created, "el guion bajo de un nombre existente no es un comodín");
    }

    [Fact]
    public async Task The_database_itself_refuses_two_names_that_differ_only_in_case()
    {
        await CreateCategoryAsync("CLOUD");

        var insertDuplicate = () => Stack.ExecuteAsync(
            "INSERT INTO categories (id, name, description, picture, picture_content_type, created_at) " +
            "SELECT gen_random_uuid(), 'cloud', '', picture, picture_content_type, now() FROM categories LIMIT 1");

        (await insertDuplicate.Should().ThrowAsync<Npgsql.PostgresException>()).Which.SqlState.Should().Be("23505");
    }

    [Fact]
    public async Task Create_reports_validation_errors_with_json_field_names()
    {
        var response = await Admin.PostAsJsonAsync("/Category", new { name = "", description = new string('d', 501) });

        var errors = (await ReadProblemAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        errors.GetProperty("name")[0].GetString().Should().Be("El nombre es obligatorio.");
        errors.GetProperty("description")[0].GetString().Should().Be("La descripción admite hasta 500 caracteres.");
    }

    [Fact]
    public async Task List_returns_the_categories_in_name_order_without_embedding_pictures()
    {
        await CreateDefaultCategoriesAsync();

        var body = await (await Admin.GetAsync("/Category")).Content.ReadAsStringAsync();
        var list = System.Text.Json.JsonSerializer.Deserialize<List<CategoryDto>>(body, Json)!;

        list.Select(category => category.Name).Should().Equal("CLOUD", "SERVIDORES");
        list.Should().OnlyContain(category => category.PictureUrl == $"/Category/{category.Id}/picture");
        body.Should().NotContain("base64", "el listado no carga las fotos");
    }

    [Fact]
    public async Task Get_fails_for_an_unknown_category()
    {
        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Category/{Guid.NewGuid()}"), HttpStatusCode.NotFound);

        problem.GetProperty("detail").GetString().Should().Be("La categoría no existe.");
    }

    [Fact]
    public async Task Picture_is_served_as_a_cacheable_image_that_cannot_run_scripts()
    {
        var category = await CreateCategoryAsync("CLOUD");

        var response = await Admin.GetAsync(category.PictureUrl);
        var content = await response.Content.ReadAsByteArrayAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/svg+xml");
        Encoding.UTF8.GetString(content).Should().Contain("<svg").And.Contain("CLOUD");
        response.Headers.ETag.Should().NotBeNull();
        response.Headers.CacheControl!.ToString().Should().Contain("max-age=3600");
        response.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("sandbox");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    [Fact]
    public async Task Picture_is_not_sent_again_when_the_client_already_has_it()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var first = await Admin.GetAsync(category.PictureUrl);
        using var request = new HttpRequestMessage(HttpMethod.Get, category.PictureUrl);
        request.Headers.IfNoneMatch.Add(first.Headers.ETag!);

        var second = await Admin.SendAsync(request);

        second.StatusCode.Should().Be(HttpStatusCode.NotModified);
        (await second.Content.ReadAsByteArrayAsync()).Should().BeEmpty();
        (await Admin.GetAsync($"/Category/{Guid.NewGuid()}/picture")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_uploaded_picture_is_stored_and_returned_byte_for_byte()
    {
        var response = await Admin.PostAsJsonAsync("/Category", new
        {
            name = "REDES",
            pictureBase64 = Convert.ToBase64String(Png),
            pictureContentType = "image/png"
        });
        var created = await ReadAsync<CategoryDto>(response, HttpStatusCode.Created);

        var picture = await Admin.GetAsync(created.PictureUrl);

        created.PictureContentType.Should().Be("image/png");
        picture.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await picture.Content.ReadAsByteArrayAsync()).Should().Equal(Png);
    }

    [Theory]
    [InlineData("image/png", "PGh0bWw+PC9odG1sPg==", "El contenido de la foto no corresponde al tipo indicado.")]
    [InlineData("text/html", "PGh0bWw+PC9odG1sPg==", "El tipo de la foto debe ser uno de")]
    [InlineData("image/png", "esto-no-es-base64", "La foto debe enviarse en base64 válido.")]
    public async Task An_upload_that_is_not_a_real_image_is_rejected(string contentType, string base64, string expected)
    {
        var response = await Admin.PostAsJsonAsync("/Category", new { name = "REDES", pictureBase64 = base64, pictureContentType = contentType });

        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        System.Text.RegularExpressions.Regex.Unescape(body).Should().Contain(expected);
    }
}

public sealed class ProductCrudTests(StackFixture stack) : IntegrationTest(stack)
{
    [Fact]
    public async Task Create_returns_the_detail_with_location_and_etag()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var supplierId = await FirstSupplierIdAsync();

        var response = await Admin.PostAsJsonAsync("/Products", new
        {
            productName = "  Atlas bogota  ",
            supplierId,
            categoryId = category.Id,
            unitPrice = 19.999,
            unitsInStock = 3
        });
        var created = await ReadAsync<ProductDetailDto>(response, HttpStatusCode.Created);

        created.ProductName.Should().Be("Atlas bogota");
        created.QuantityPerUnit.Should().Be("1 unidad", "es el valor por defecto");
        created.UnitPrice.Should().Be(20.00m);
        created.CategoryName.Should().Be("CLOUD");
        created.SupplierId.Should().Be(supplierId);
        response.Headers.Location!.OriginalString.Should().Be($"/Products/{created.ProductId}");
        response.Headers.ETag!.Tag.Should().Be($"\"{created.Version}\"");
    }

    [Fact]
    public async Task Detail_includes_the_category_picture_ready_for_an_image_tag()
    {
        var category = await CreateCategoryAsync("SERVIDORES");
        var product = await CreateProductAsync(category.Id);

        var response = await Admin.GetAsync($"/Products/{product.ProductId}");
        var detail = await ReadAsync<ProductDetailDto>(response);

        detail.CategoryPicture.Should().StartWith("data:image/svg+xml;base64,");
        var svg = Encoding.UTF8.GetString(Convert.FromBase64String(detail.CategoryPicture.Split(',')[1]));
        svg.Should().Contain("<svg").And.Contain("SERVIDORES");
        detail.CategoryPictureUrl.Should().Be($"/Category/{category.Id}/picture");
        detail.CategoryDescription.Should().Be("Categoría SERVIDORES");
        response.Headers.ETag!.Tag.Should().Be($"\"{detail.Version}\"");
        response.Headers.CacheControl!.ToString().Should().Contain("no-cache");
    }

    [Fact]
    public async Task Detail_answers_not_modified_while_the_product_does_not_change()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);
        var etag = (await Admin.GetAsync($"/Products/{product.ProductId}")).Headers.ETag!;

        async Task<HttpResponseMessage> Revalidate()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/Products/{product.ProductId}");
            request.Headers.IfNoneMatch.Add(etag);
            return await Admin.SendAsync(request);
        }

        (await Revalidate()).StatusCode.Should().Be(HttpStatusCode.NotModified);

        await UpdateAsync(product.ProductId, category.Id, "Otro nombre");
        (await Revalidate()).StatusCode.Should().Be(HttpStatusCode.OK, "la versión cambió con la actualización");
    }

    [Fact]
    public async Task Update_replaces_the_product_and_issues_a_new_version()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);

        var response = await UpdateAsync(product.ProductId, category.Id, "Rack de borde editado", discontinued: true);
        var updated = await ReadAsync<ProductDetailDto>(response);

        updated.ProductName.Should().Be("Rack de borde editado");
        updated.Discontinued.Should().BeTrue();
        updated.UnitPrice.Should().Be(1800m);
        updated.Version.Should().NotBe(product.Version);
        response.Headers.ETag!.Tag.Should().Be($"\"{updated.Version}\"");

        var reloaded = await ReadAsync<ProductDetailDto>(await Admin.GetAsync($"/Products/{product.ProductId}"));
        reloaded.Should().BeEquivalentTo(updated);
    }

    [Fact]
    public async Task Update_with_a_stale_version_is_refused_and_with_the_current_one_is_accepted()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);
        var stale = new EntityTagHeaderValue($"\"{product.Version}\"");
        var current = (await UpdateAsync(product.ProductId, category.Id, "Primera edición")).Headers.ETag!;

        var refused = await UpdateAsync(product.ProductId, category.Id, "Edición perdida", ifMatch: stale);
        var accepted = await UpdateAsync(product.ProductId, category.Id, "Segunda edición", ifMatch: current);

        var problem = await ReadProblemAsync(refused, HttpStatusCode.PreconditionFailed);
        problem.GetProperty("title").GetString().Should().Be("Precondición fallida");
        (await ReadAsync<ProductDetailDto>(accepted)).ProductName.Should().Be("Segunda edición");
    }

    [Fact]
    public async Task Update_without_if_match_or_with_a_wildcard_does_not_check_the_version()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);

        (await UpdateAsync(product.ProductId, category.Id, "Sin cabecera")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await UpdateAsync(product.ProductId, category.Id, "Con comodín", ifMatch: EntityTagHeaderValue.Any)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Update_and_delete_fail_for_an_unknown_product()
    {
        var category = await CreateCategoryAsync("CLOUD");

        await ReadProblemAsync(await UpdateAsync(Guid.NewGuid(), category.Id, "Nadie"), HttpStatusCode.NotFound);
        await ReadProblemAsync(await Admin.DeleteAsync($"/Products/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
        await ReadProblemAsync(await Admin.GetAsync("/Products/123"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_removes_the_product()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);

        (await Admin.DeleteAsync($"/Products/{product.ProductId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await Admin.GetAsync($"/Products/{product.ProductId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ListAsync("")).TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Delete_is_refused_while_an_order_still_references_the_product()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);
        await Stack.ExecuteAsync("INSERT INTO orders (order_id, freight) VALUES ('11111111-1111-1111-1111-111111111111', 0)");
        await Stack.ExecuteAsync(
            $"INSERT INTO order_details (order_id, product_id, unit_price, quantity, discount) VALUES ('11111111-1111-1111-1111-111111111111', '{product.ProductId}', 1, 1, 0)");

        var response = await Admin.DeleteAsync($"/Products/{product.ProductId}");

        await ReadProblemAsync(response, HttpStatusCode.Conflict);
        (await Admin.GetAsync($"/Products/{product.ProductId}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_reports_every_invalid_field_with_json_names()
    {
        var response = await Admin.PostAsJsonAsync("/Products", new { productName = "x", unitPrice = -5, unitsInStock = -1 });

        var errors = (await ReadProblemAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        errors.GetProperty("productName")[0].GetString().Should().Be("El nombre debe tener al menos 2 caracteres.");
        errors.GetProperty("unitPrice")[0].GetString().Should().Be("El precio no puede ser negativo.");
        errors.GetProperty("unitsInStock")[0].GetString().Should().Be("El stock no puede ser negativo.");
        errors.GetProperty("categoryId")[0].GetString().Should().Be("La categoría es obligatoria.");
        errors.GetProperty("supplierId")[0].GetString().Should().Be("El proveedor es obligatorio.");
    }

    [Fact]
    public async Task Create_rejects_references_that_do_not_exist()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var supplierId = await FirstSupplierIdAsync();

        var unknownCategory = await Admin.PostAsJsonAsync("/Products", new { productName = "Atlas", supplierId, categoryId = Guid.NewGuid(), unitPrice = 1 });
        var unknownSupplier = await Admin.PostAsJsonAsync("/Products", new { productName = "Atlas", supplierId = Guid.NewGuid(), categoryId = category.Id, unitPrice = 1 });

        (await ReadProblemAsync(unknownCategory, HttpStatusCode.BadRequest)).GetProperty("errors").GetProperty("categoryId")[0].GetString()
            .Should().Be("La categoría no existe.");
        (await ReadProblemAsync(unknownSupplier, HttpStatusCode.BadRequest)).GetProperty("errors").GetProperty("supplierId")[0].GetString()
            .Should().Be("El proveedor no existe.");
    }

    [Theory]
    [InlineData("{\"productName\":", "productName")]
    [InlineData("{\"productName\":\"Atlas\",\"unitPrice\":\"caro\"}", "unitPrice")]
    [InlineData("", "body")]
    public async Task Malformed_bodies_get_the_same_error_shape_in_spanish(string json, string expectedKey)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await Admin.PostAsync("/Products", content);

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        problem.GetProperty("title").GetString().Should().Be("Solicitud inválida");
        var message = problem.GetProperty("errors").GetProperty(expectedKey)[0].GetString();
        message.Should().NotBeNullOrWhiteSpace().And.NotContain("JSON value").And.NotContain("The ");
    }

    [Fact]
    public async Task Sending_something_other_than_json_is_refused()
    {
        using var content = new StringContent("productName=Atlas", Encoding.UTF8, "text/plain");

        var response = await Admin.PostAsync("/Products", content);

        var problem = await ReadProblemAsync(response, HttpStatusCode.UnsupportedMediaType);
        problem.GetProperty("title").GetString().Should().Be("Tipo de contenido no admitido");
    }

    private async Task<HttpResponseMessage> UpdateAsync(
        Guid id,
        Guid categoryId,
        string name,
        bool discontinued = false,
        EntityTagHeaderValue? ifMatch = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/Products/{id}");
        request.Content = JsonContent.Create(new
        {
            productName = name,
            supplierId = await FirstSupplierIdAsync(),
            categoryId,
            quantityPerUnit = "2 nodos",
            unitPrice = 1800,
            unitsInStock = 6,
            unitsOnOrder = 0,
            reorderLevel = 3,
            discontinued
        });
        if (ifMatch is not null)
        {
            request.Headers.IfMatch.Add(ifMatch);
        }

        return await Admin.SendAsync(request);
    }
}
