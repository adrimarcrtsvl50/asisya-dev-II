using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Asisya.IntegrationTests;

public sealed class ProductsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly CustomWebApplicationFactory _factory;

    public ProductsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Protected_catalog_requires_a_token()
    {
        var response = await _factory.CreateClient().GetAsync("/Products");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EndToEnd_creates_categories_loads_products_filters_and_reads_the_picture()
    {
        var client = await AuthenticatedClientAsync();

        var missing = await client.PostAsJsonAsync("/Product", new { generateRandomCount = 5, targetCategoryNames = new[] { "SERVIDORES", "CLOUD" } });
        var missingBody = await missing.Content.ReadAsStringAsync();
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        missingBody.Should().Contain("SERVIDORES");

        var servers = await CreateCategoryAsync(client, "SERVIDORES", "Infraestructura física");
        var cloud = await CreateCategoryAsync(client, "CLOUD", "Servicios elásticos");
        servers.HasPicture.Should().BeTrue();
        cloud.HasPicture.Should().BeTrue();

        var duplicate = await client.PostAsJsonAsync("/Category", new { name = "SERVIDORES", description = "otra" });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var suppliers = await client.GetFromJsonAsync<List<SupplierItem>>("/Supplier", JsonOptions);
        suppliers.Should().NotBeNullOrEmpty();

        var bulk = await client.PostAsJsonAsync("/Product", new
        {
            generateRandomCount = 500,
            targetCategoryNames = new[] { "SERVIDORES", "CLOUD" },
            mode = "sync"
        });
        var bulkText = await bulk.Content.ReadAsStringAsync();
        bulk.IsSuccessStatusCode.Should().BeTrue(bulkText);
        var bulkBody = JsonSerializer.Deserialize<BulkItem>(bulkText, JsonOptions);
        bulkBody!.InsertedCount.Should().Be(500);
        bulkBody.Status.Should().Be("Completed");

        var page = await client.GetFromJsonAsync<ProductPage>("/Products?page=1&pageSize=10&sortBy=productName&descending=false", JsonOptions);
        page.Should().NotBeNull();
        page!.TotalCount.Should().Be(500);
        page.Items.Should().HaveCount(10);

        var byName = await client.GetFromJsonAsync<ProductPage>("/Products?page=1&pageSize=10&categoryName=SERVIDORES", JsonOptions);
        byName!.Items.Should().NotBeEmpty();
        byName.Items.Should().OnlyContain(item => item.CategoryName == "SERVIDORES");

        var filtered = await client.GetFromJsonAsync<ProductPage>($"/api/Products?categoryId={servers.Id}&pageSize=50", JsonOptions);
        filtered!.TotalCount.Should().Be(250);
        filtered.Items.Should().OnlyContain(item => item.CategoryId == servers.Id);

        var detail = await client.GetFromJsonAsync<ProductDetail>($"/Products/{page.Items[0].ProductId}", JsonOptions);
        detail.Should().NotBeNull();
        detail!.CategoryPicture.Should().StartWith("data:image/svg+xml;base64,");
        detail.CategoryPictureBase64.Should().NotBeNullOrWhiteSpace();

        var created = await client.PostAsJsonAsync("/Products", new
        {
            productName = "Rack de borde",
            supplierId = suppliers![0].Id,
            categoryId = cloud.Id,
            quantityPerUnit = "1 nodo",
            unitPrice = 1500,
            unitsInStock = 4,
            unitsOnOrder = 1,
            reorderLevel = 2,
            discontinued = false
        });
        var createdBody = await created.Content.ReadFromJsonAsync<ProductDetail>(JsonOptions);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        createdBody!.ProductName.Should().Be("Rack de borde");

        var updated = await client.PutAsJsonAsync($"/Products/{createdBody.ProductId}", new
        {
            productName = "Rack de borde editado",
            supplierId = suppliers[0].Id,
            categoryId = cloud.Id,
            quantityPerUnit = "2 nodos",
            unitPrice = 1800,
            unitsInStock = 6,
            unitsOnOrder = 0,
            reorderLevel = 3,
            discontinued = true
        });
        var updatedBody = await updated.Content.ReadFromJsonAsync<ProductDetail>(JsonOptions);
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        updatedBody!.ProductName.Should().Be("Rack de borde editado");
        updatedBody.Discontinued.Should().BeTrue();

        var deleted = await client.DeleteAsync($"/Products/{createdBody.ProductId}");
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var missingProduct = await client.GetAsync($"/Products/{createdBody.ProductId}");
        missingProduct.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = "admin", password = "Admin123!" });
        var body = await login.Content.ReadAsStringAsync();
        login.IsSuccessStatusCode.Should().BeTrue(body);
        var token = JsonSerializer.Deserialize<LoginItem>(body, JsonOptions);
        token!.Token.Should().NotBeNullOrWhiteSpace();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    private static async Task<CategoryItem> CreateCategoryAsync(HttpClient client, string name, string description)
    {
        var response = await client.PostAsJsonAsync("/Category", new { name, description });
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.Created, body);
        var category = JsonSerializer.Deserialize<CategoryItem>(body, JsonOptions);
        category.Should().NotBeNull();
        return category!;
    }

    private sealed class LoginItem
    {
        public string Token { get; set; } = string.Empty;
    }

    private sealed class CategoryItem
    {
        public Guid Id { get; set; }

        public bool HasPicture { get; set; }
    }

    private sealed class SupplierItem
    {
        public Guid Id { get; set; }
    }

    private sealed class BulkItem
    {
        public string Status { get; set; } = string.Empty;

        public int InsertedCount { get; set; }
    }

    private sealed class ProductPage
    {
        public List<ProductItem> Items { get; set; } = [];

        public int TotalCount { get; set; }
    }

    private sealed class ProductItem
    {
        public Guid ProductId { get; set; }

        public Guid CategoryId { get; set; }

        public string CategoryName { get; set; } = string.Empty;
    }

    private sealed class ProductDetail
    {
        public Guid ProductId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string CategoryPicture { get; set; } = string.Empty;

        public string? CategoryPictureBase64 { get; set; }

        public bool Discontinued { get; set; }
    }
}
