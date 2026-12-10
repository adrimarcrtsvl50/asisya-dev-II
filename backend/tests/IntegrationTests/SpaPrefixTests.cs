using System.Net;
using System.Net.Http.Json;
using Asisya.Application.Dtos;
using Asisya.Domain.Enums;
using Asisya.IntegrationTests.Support;
using FluentAssertions;

namespace Asisya.IntegrationTests;

/// <summary>
/// La SPA publica la API bajo <c>/api</c>. Las mismas rutas responden con y sin el prefijo, y los enlaces
/// que devuelve la API (cabecera <c>Location</c>, ruta de las fotos) se pueden seguir tal como llegan.
/// </summary>
public sealed class SpaPrefixTests(StackFixture stack) : IntegrationTest(stack)
{
    [Fact]
    public async Task A_category_created_under_the_prefix_points_to_itself_and_to_its_picture_under_the_prefix()
    {
        var response = await Admin.PostAsJsonAsync("/api/Category", new { name = "CLOUD" });
        var created = await ReadAsync<CategoryDto>(response, HttpStatusCode.Created);

        response.Headers.Location!.OriginalString.Should().Be($"/api/Category/{created.Id}");
        created.PictureUrl.Should().Be($"/api/Category/{created.Id}/picture");

        var followed = await ReadAsync<CategoryDto>(await Admin.GetAsync(response.Headers.Location));
        followed.Should().BeEquivalentTo(created);

        var picture = await Admin.GetAsync(created.PictureUrl);
        picture.StatusCode.Should().Be(HttpStatusCode.OK);
        picture.Content.Headers.ContentType!.MediaType.Should().Be("image/svg+xml");
    }

    [Fact]
    public async Task Without_the_prefix_the_links_start_at_the_root()
    {
        var response = await Admin.PostAsJsonAsync("/Category", new { name = "CLOUD" });
        var created = await ReadAsync<CategoryDto>(response, HttpStatusCode.Created);

        response.Headers.Location!.OriginalString.Should().Be($"/Category/{created.Id}");
        created.PictureUrl.Should().Be($"/Category/{created.Id}/picture");
        (await ReadAsync<List<CategoryDto>>(await Admin.GetAsync("/Category")))
            .Should().ContainSingle().Which.PictureUrl.Should().Be($"/Category/{created.Id}/picture");
    }

    [Fact]
    public async Task The_same_data_is_served_with_and_without_the_prefix()
    {
        var category = await CreateCategoryAsync("SERVIDORES");
        var product = await CreateProductAsync(category.Id);

        var prefixedList = await ListAsync("?pageSize=5");
        var prefixed = await ReadAsync<PagedResultDto<ProductListItemDto>>(await Admin.GetAsync("/api/Products?pageSize=5"));
        var detail = await ReadAsync<ProductDetailDto>(await Admin.GetAsync($"/api/Products/{product.ProductId}"));
        var categories = await ReadAsync<List<CategoryDto>>(await Admin.GetAsync("/api/Category"));

        prefixed.Should().BeEquivalentTo(prefixedList);
        detail.CategoryPictureUrl.Should().Be($"/api/Category/{category.Id}/picture");
        detail.Should().BeEquivalentTo(product, options => options.Excluding(item => item.CategoryPictureUrl));
        categories.Should().ContainSingle().Which.PictureUrl.Should().Be($"/api/Category/{category.Id}/picture");
        (await Admin.GetAsync(detail.CategoryPictureUrl)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_product_created_and_a_job_queued_under_the_prefix_can_be_followed()
    {
        var (servers, _) = await CreateDefaultCategoriesAsync();
        var supplierId = await FirstSupplierIdAsync();

        var created = await Admin.PostAsJsonAsync(
            "/api/Products", new { productName = "Rack de borde", supplierId, categoryId = servers.Id, unitPrice = 10m, unitsInStock = 1 });
        var product = await ReadAsync<ProductDetailDto>(created, HttpStatusCode.Created);
        var queued = await Admin.PostAsJsonAsync("/api/Product", new { count = 5, mode = "async" });
        var job = await ReadAsync<BulkOperationResponseDto>(queued, HttpStatusCode.Accepted);

        created.Headers.Location!.OriginalString.Should().Be($"/api/Products/{product.ProductId}");
        (await Admin.GetAsync(created.Headers.Location)).StatusCode.Should().Be(HttpStatusCode.OK);
        queued.Headers.Location!.OriginalString.Should().Be($"/api/Product/jobs/{job.JobId}");
        (await ReadAsync<BulkJobDto>(await Admin.GetAsync(queued.Headers.Location))).Status.Should().Be(nameof(BulkJobStatus.Queued));
    }

    [Fact]
    public async Task Errors_under_the_prefix_show_the_path_the_client_requested()
    {
        var missing = Guid.NewGuid();
        using var anonymous = Api.Anonymous();

        var notFound = await ReadProblemAsync(await Admin.GetAsync($"/api/Products/{missing}"), HttpStatusCode.NotFound);
        var unauthorized = await ReadProblemAsync(await anonymous.GetAsync("/api/Products"), HttpStatusCode.Unauthorized);
        var direct = await ReadProblemAsync(await Admin.GetAsync($"/Products/{missing}"), HttpStatusCode.NotFound);

        notFound.GetProperty("instance").GetString().Should().Be($"/api/Products/{missing}");
        unauthorized.GetProperty("instance").GetString().Should().Be("/api/Products");
        direct.GetProperty("instance").GetString().Should().Be($"/Products/{missing}");
    }

    [Fact]
    public async Task The_prefix_only_matches_a_whole_segment()
    {
        using var anonymous = Api.Anonymous();

        (await anonymous.GetAsync("/api/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
        await ReadProblemAsync(await Admin.GetAsync("/apiProducts"), HttpStatusCode.NotFound);
        await ReadProblemAsync(await Admin.GetAsync("/api/api/Products"), HttpStatusCode.NotFound);
    }
}
