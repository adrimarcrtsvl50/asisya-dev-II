using System.Net;
using Asisya.Application.Dtos;
using Asisya.IntegrationTests.Support;
using FluentAssertions;

namespace Asisya.IntegrationTests;

/// <summary>Consultas sobre 1.200 productos generados: 600 por categoría.</summary>
public sealed class ProductQueryTests(StackFixture stack) : IntegrationTest(stack)
{
    private const int Total = 1200;
    private const int PageSize = 100;

    private CategoryDto _servers = null!;
    private CategoryDto _cloud = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        (_servers, _cloud) = await CreateDefaultCategoriesAsync();
        await GenerateAsync(Total);
    }

    [Fact]
    public async Task Listing_reports_totals_and_echoes_the_paging()
    {
        var page = await ListAsync("?page=2&pageSize=50");

        page.Items.Should().HaveCount(50);
        page.Page.Should().Be(2);
        page.PageSize.Should().Be(50);
        page.TotalCount.Should().Be(Total);
        page.TotalPages.Should().Be(24);
        page.DiscontinuedCount.Should().Be(71, "cuenta todos los productos filtrados, no solo los de la página");
        page.ActiveCount.Should().Be(Total - 71);
        var atOrBelowReorder = await ListAsync("?maxStock=10");
        page.LowStockCount.Should().Be(atOrBelowReorder.TotalCount, "los productos generados se reordenan al llegar a 10 unidades");
        atOrBelowReorder.LowStockCount.Should().Be(atOrBelowReorder.TotalCount);
    }

    [Fact]
    public async Task Listing_uses_twenty_items_and_newest_first_by_default()
    {
        var page = await ListAsync("");

        page.Items.Should().HaveCount(20);
        page.Items.Select(item => item.CreatedAt).Should().BeInDescendingOrder();
    }

    [Theory]
    [InlineData("createdAt", true)]
    [InlineData("createdAt", false)]
    [InlineData("name", true)]
    [InlineData("name", false)]
    [InlineData("price", true)]
    [InlineData("price", false)]
    [InlineData("stock", true)]
    [InlineData("stock", false)]
    public async Task Walking_every_page_returns_each_product_exactly_once(string sortBy, bool descending)
    {
        var ids = new List<Guid>();
        for (var page = 1; page <= Total / PageSize; page++)
        {
            var result = await ListAsync($"?sortBy={sortBy}&descending={descending}&pageSize={PageSize}&page={page}");
            ids.AddRange(result.Items.Select(item => item.ProductId));
        }

        ids.Should().HaveCount(Total).And.OnlyHaveUniqueItems("un orden sin desempate repetiría u omitiría productos entre páginas");
    }

    [Fact]
    public async Task Paging_stays_stable_when_a_filter_is_combined_with_a_sort_full_of_ties()
    {
        var ids = new List<Guid>();
        for (var page = 1; page <= 6; page++)
        {
            var result = await ListAsync($"?categoryId={_cloud.Id}&sortBy=stock&descending=false&pageSize={PageSize}&page={page}");
            result.Items.Should().OnlyContain(item => item.CategoryId == _cloud.Id);
            ids.AddRange(result.Items.Select(item => item.ProductId));
        }

        ids.Should().HaveCount(600).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Sorting_follows_the_requested_field_and_direction()
    {
        var cheapestFirst = await ListAsync("?sortBy=price&descending=false&pageSize=100");
        var fullestFirst = await ListAsync("?sortBy=unitsInStock&descending=true&pageSize=100");
        var oldestFirst = await ListAsync("?sortBy=createdAt&descending=false&pageSize=100");

        cheapestFirst.Items.Select(item => item.UnitPrice).Should().BeInAscendingOrder();
        fullestFirst.Items.Select(item => item.UnitsInStock).Should().BeInDescendingOrder();
        oldestFirst.Items.Select(item => item.CreatedAt).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Filters_by_category_accept_the_id_or_the_name_in_any_case()
    {
        var byId = await ListAsync($"?categoryId={_servers.Id}&pageSize=100");
        var byName = await ListAsync("?categoryName=cloud&pageSize=100");

        byId.TotalCount.Should().Be(600);
        byId.Items.Should().OnlyContain(item => item.CategoryName == "SERVIDORES");
        byName.TotalCount.Should().Be(600);
        byName.Items.Should().OnlyContain(item => item.CategoryId == _cloud.Id);
        (await ListAsync("?categoryName=clou")).TotalCount.Should().Be(0, "el nombre de la categoría se compara completo");
    }

    [Fact]
    public async Task Filters_by_price_stock_and_status_can_be_combined()
    {
        var discontinued = await ListAsync("?discontinued=true&pageSize=100");
        var priced = await ListAsync("?minPrice=1000&maxPrice=5000&pageSize=100");
        var stocked = await ListAsync("?minStock=100&maxStock=150&pageSize=100");
        var combined = await ListAsync($"?categoryId={_servers.Id}&discontinued=false&minPrice=1000&maxStock=200&pageSize=100");

        discontinued.TotalCount.Should().Be(71, "uno de cada 17 productos generados está descontinuado");
        discontinued.Items.Should().OnlyContain(item => item.Discontinued);
        discontinued.DiscontinuedCount.Should().Be(71);
        combined.DiscontinuedCount.Should().Be(0);
        priced.Items.Should().NotBeEmpty().And.OnlyContain(item => item.UnitPrice >= 1000 && item.UnitPrice <= 5000);
        stocked.Items.Should().NotBeEmpty().And.OnlyContain(item => item.UnitsInStock >= 100 && item.UnitsInStock <= 150);
        combined.Items.Should().NotBeEmpty().And.OnlyContain(item =>
            item.CategoryId == _servers.Id && !item.Discontinued && item.UnitPrice >= 1000 && item.UnitsInStock <= 200);
    }

    [Fact]
    public async Task Search_ignores_case_and_looks_in_the_name_and_in_the_unit()
    {
        var byName = await ListAsync("?search=ATLAS&pageSize=100");
        var byUnit = await ListAsync("?search=instancia&pageSize=100");
        var exact = await ListAsync("?search=bogota-1191");

        byName.TotalCount.Should().Be(120, "Atlas es uno de los cinco modelos de la categoría CLOUD");
        byName.Items.Should().OnlyContain(item => item.ProductName.Contains("Atlas", StringComparison.OrdinalIgnoreCase));
        byUnit.TotalCount.Should().Be(600);
        byUnit.Items.Should().OnlyContain(item => item.QuantityPerUnit == "1 instancia / hora");
        exact.Items.Should().ContainSingle().Which.ProductName.Should().EndWith("bogota-1191");
    }

    [Theory]
    [InlineData("Atlas%25")]
    [InlineData("%25bogota")]
    [InlineData("Atl%25s")]
    [InlineData("bog_ta")]
    public async Task Search_treats_wildcard_characters_as_plain_text(string search) =>
        (await ListAsync($"?search={search}")).TotalCount.Should().Be(0, "ningún producto contiene ese texto literal");

    [Fact]
    public async Task Search_finds_names_that_contain_wildcard_characters_literally()
    {
        await CreateProductAsync(_cloud.Id, "Disco 100% SSD_v2");
        await CreateProductAsync(_cloud.Id, "Disco 1000 SSDxv2");

        (await ListAsync("?search=100%25")).Items.Should().ContainSingle("el signo % no actúa como comodín")
            .Which.ProductName.Should().Be("Disco 100% SSD_v2");
        (await ListAsync("?search=SSD_v2")).Items.Should().ContainSingle("el guion bajo no actúa como comodín")
            .Which.ProductName.Should().Be("Disco 100% SSD_v2");
    }

    [Fact]
    public async Task The_category_name_filter_treats_wildcard_characters_as_plain_text()
    {
        var literal = await CreateCategoryAsync("EDGE_1");
        var lookalike = await CreateCategoryAsync("EDGEX1");
        await CreateProductAsync(literal.Id, "Nodo de borde literal");
        await CreateProductAsync(lookalike.Id, "Nodo de borde parecido");

        var page = await ListAsync("?categoryName=edge_1");

        page.Items.Should().ContainSingle().Which.ProductName.Should().Be("Nodo de borde literal");
    }

    [Theory]
    [InlineData("a")]
    [InlineData("zq")]
    [InlineData("1U")]
    [InlineData("%25%25%25")]
    [InlineData("a-b")]
    public async Task A_search_the_text_index_cannot_serve_is_rejected(string search)
    {
        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Products?search={search}"), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").GetProperty("search")[0].GetString()
            .Should().Be("La búsqueda debe incluir al menos 3 letras o números seguidos.");
    }

    [Fact]
    public async Task Search_results_reflect_new_products_at_once()
    {
        (await ListAsync("?search=unicornio")).TotalCount.Should().Be(0);

        await CreateProductAsync(_cloud.Id, "Nodo unicornio");

        (await ListAsync("?search=unicornio")).TotalCount.Should().Be(1);
    }

    [Theory]
    [InlineData("?sortBy=foo", "sortBy", "El orden debe ser uno de: createdAt, name, price, stock.")]
    [InlineData("?pageSize=101", "pageSize", "El tamaño de página debe estar entre 1 y 100.")]
    [InlineData("?pageSize=0", "pageSize", "El tamaño de página debe estar entre 1 y 100.")]
    [InlineData("?page=0", "page", "La página debe ser 1 o mayor.")]
    [InlineData("?minPrice=10&maxPrice=5", "maxPrice", "El precio máximo no puede ser menor que el mínimo.")]
    [InlineData("?minStock=10&maxStock=5", "maxStock", "El stock máximo no puede ser menor que el mínimo.")]
    [InlineData("?minPrice=-1", "minPrice", "El precio mínimo no puede ser negativo.")]
    public async Task Invalid_parameters_are_rejected_instead_of_silently_corrected(string query, string field, string message)
    {
        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Products{query}"), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").GetProperty(field)[0].GetString().Should().Be(message);
    }

    [Theory]
    [InlineData("?page=abc", "page")]
    [InlineData("?categoryId=no-es-un-guid", "categoryId")]
    [InlineData("?discontinued=quizas", "discontinued")]
    public async Task Parameters_of_the_wrong_type_are_explained_in_spanish(string query, string field)
    {
        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Products{query}"), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").GetProperty(field)[0].GetString().Should().Contain("no es válido");
    }

    [Fact]
    public async Task A_page_beyond_the_end_is_empty_but_keeps_the_total()
    {
        var page = await ListAsync("?page=500&pageSize=100");

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(Total);
    }

    [Fact]
    public async Task The_api_reports_its_version_and_rejects_versions_it_does_not_serve()
    {
        using var current = new HttpRequestMessage(HttpMethod.Get, "/Products");
        current.Headers.Add("X-Api-Version", "1.0");
        using var future = new HttpRequestMessage(HttpMethod.Get, "/Products");
        future.Headers.Add("X-Api-Version", "9.0");

        var accepted = await Admin.SendAsync(current);
        var rejected = await Admin.SendAsync(future);

        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        accepted.Headers.GetValues("api-supported-versions").Should().Equal("1.0");
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
