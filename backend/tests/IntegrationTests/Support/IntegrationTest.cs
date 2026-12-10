using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Asisya.Application.Dtos;
using Asisya.Domain.Security;
using FluentAssertions;

namespace Asisya.IntegrationTests.Support;

/// <summary>Base de las pruebas de integración: cada prueba empieza con el catálogo vacío.</summary>
[Collection(StackGroup.Name)]
public abstract class IntegrationTest(StackFixture stack) : IAsyncLifetime
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private HttpClient? _admin;

    protected StackFixture Stack { get; } = stack;

    protected ApiFactory Api => Stack.Api;

    protected HttpClient Admin => _admin ??= Api.Admin();

    public virtual Task InitializeAsync() => Stack.ResetAsync();

    public virtual Task DisposeAsync()
    {
        _admin?.Dispose();
        return Task.CompletedTask;
    }

    protected HttpClient Reader() => Api.ClientFor(Roles.Reader);

    protected HttpClient Editor() => Api.ClientFor(Roles.Editor);

    protected HttpClient Service() => Api.ClientFor(Roles.Service);

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }

    /// <summary>Comprueba que la respuesta de error tenga la forma común y devuelve su cuerpo.</summary>
    protected static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", body);

        var problem = JsonSerializer.Deserialize<JsonElement>(body, Json);
        problem.GetProperty("status").GetInt32().Should().Be((int)expected);
        problem.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        problem.GetProperty("traceId").GetString().Should().NotBeNullOrWhiteSpace();
        return problem;
    }

    protected async Task<CategoryDto> CreateCategoryAsync(string name, HttpClient? client = null)
    {
        var response = await (client ?? Admin).PostAsJsonAsync("/Category", new { name, description = $"Categoría {name}" });
        return await ReadAsync<CategoryDto>(response, HttpStatusCode.Created);
    }

    protected async Task<(CategoryDto Servers, CategoryDto Cloud)> CreateDefaultCategoriesAsync() =>
        (await CreateCategoryAsync("SERVIDORES"), await CreateCategoryAsync("CLOUD"));

    protected async Task<BulkOperationResponseDto> GenerateAsync(int count)
    {
        var response = await Admin.PostAsJsonAsync("/Product", new { count, mode = "sync" });
        return await ReadAsync<BulkOperationResponseDto>(response);
    }

    protected async Task<Guid> FirstSupplierIdAsync()
    {
        var suppliers = await ReadAsync<List<SupplierDto>>(await Admin.GetAsync("/Supplier"));
        return suppliers[0].Id;
    }

    protected async Task<ProductDetailDto> CreateProductAsync(Guid categoryId, string name = "Rack de borde", decimal price = 1500m)
    {
        var response = await Admin.PostAsJsonAsync("/Products", new
        {
            productName = name,
            supplierId = await FirstSupplierIdAsync(),
            categoryId,
            quantityPerUnit = "1 nodo",
            unitPrice = price,
            unitsInStock = 4,
            unitsOnOrder = 1,
            reorderLevel = 2,
            discontinued = false
        });
        return await ReadAsync<ProductDetailDto>(response, HttpStatusCode.Created);
    }

    protected Task<PagedResultDto<ProductListItemDto>> ListAsync(string query, HttpClient? client = null) =>
        ListWithAsync(client ?? Admin, query);

    protected static async Task<PagedResultDto<ProductListItemDto>> ListWithAsync(HttpClient client, string query) =>
        await ReadAsync<PagedResultDto<ProductListItemDto>>(await client.GetAsync($"/Products{query}"));

    protected Task<long> CountProductsAsync() => Stack.ScalarAsync<long>("SELECT count(*) FROM products");
}
