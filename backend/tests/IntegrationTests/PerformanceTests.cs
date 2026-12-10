using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Asisya.Application.Dtos;
using Asisya.IntegrationTests.Support;
using FluentAssertions;
using Npgsql;
using Xunit.Abstractions;

namespace Asisya.IntegrationTests;

/// <summary>
/// La carga de 100.000 productos que pide la prueba, a través de la API, y las consultas sobre ese volumen.
/// Los presupuestos de tiempo son holgados para que valgan también en un agente de integración continua.
/// </summary>
[Trait("Category", "Performance")]
public sealed class PerformanceTests(StackFixture stack, ITestOutputHelper output) : IntegrationTest(stack)
{
    private const int Volume = 100_000;

    private static readonly TimeSpan LoadBudget = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan QueryBudget = TimeSpan.FromSeconds(3);

    [Fact]
    public async Task One_hundred_thousand_products_load_through_the_api_and_stay_fast_to_query()
    {
        var (servers, cloud) = await CreateDefaultCategoriesAsync();

        var watch = Stopwatch.StartNew();
        var load = await ReadAsync<BulkOperationResponseDto>(await Admin.PostAsJsonAsync("/Product", new { count = Volume, mode = "sync" }));
        watch.Stop();
        output.WriteLine($"Carga de {Volume} productos: {watch.ElapsedMilliseconds} ms (inserción: {load.ElapsedMilliseconds} ms)");

        load.InsertedCount.Should().Be(Volume);
        watch.Elapsed.Should().BeLessThan(LoadBudget);
        (await Stack.ScalarAsync<long>($"SELECT count(*) FROM products WHERE category_id = '{servers.Id}'")).Should().Be(Volume / 2);
        (await Stack.ScalarAsync<long>($"SELECT count(*) FROM products WHERE category_id = '{cloud.Id}'")).Should().Be(Volume / 2);

        // La propia carga pone al día la tabla: los planes que se comprueban abajo valen desde la primera
        // consulta, sin esperar al autovacuum. Las estadísticas reflejan el volumen y las páginas nuevas
        // ya figuran como visibles, que es lo que permite contar leyendo solo un índice.
        (await Stack.ScalarAsync<long>("SELECT reltuples::bigint FROM pg_class WHERE relname = 'products'"))
            .Should().BeCloseTo(Volume, 5_000);
        (await Stack.ScalarAsync<double>(
                "SELECT relallvisible::float8 / GREATEST(relpages, 1) FROM pg_class WHERE relname = 'products'"))
            .Should().BeGreaterThan(0.9, "la carga marca las páginas como visibles");
        await ExplainAsync("SELECT count(*) FROM products");

        await Timed("Primera página (orden por defecto)", () => ListAsync("?pageSize=100"));
        await Timed("Página 1000 de 1000", async () => (await ListAsync("?page=1000&pageSize=100")).Items.Should().HaveCount(100));
        await Timed("Búsqueda selectiva", async () => (await ListAsync("?search=bogota-99996")).TotalCount.Should().Be(1));
        await Timed("Filtro por categoría y precio", () => ListAsync($"?categoryId={cloud.Id}&minPrice=100&maxPrice=200&sortBy=price"));

        var ids = new List<Guid>();
        for (var page = 1; page <= 10; page++)
        {
            var result = await ListAsync($"?categoryId={cloud.Id}&sortBy=stock&descending=false&pageSize=100&page={page}");
            ids.AddRange(result.Items.Select(item => item.ProductId));
        }

        ids.Should().HaveCount(1000).And.OnlyHaveUniqueItems("con 250 valores de stock para 100.000 filas, sin desempate habría repetidos");

        var defaultSortPlan = await ExplainAsync("SELECT id FROM products ORDER BY created_at DESC, id DESC LIMIT 20");
        defaultSortPlan.Should().Contain("ix_products_created_at_id").And.NotContain("Seq Scan");

        var stockSortPlan = await ExplainAsync("SELECT id FROM products ORDER BY units_in_stock, id LIMIT 100 OFFSET 500");
        stockSortPlan.Should().Contain("ix_products_units_in_stock_id").And.NotContain("Seq Scan");

        var searchPlan = await ExplainAsync(SearchCount("bogota-99996"));
        searchPlan.Should().Contain("BitmapOr")
            .And.Contain("ix_products_product_name_trgm")
            .And.Contain("ix_products_quantity_per_unit_trgm")
            .And.NotContain("Seq Scan");

        // El texto más corto que acepta la API (tres letras o números seguidos) ya le basta al índice.
        var shortestSearchPlan = await ExplainAsync(SearchCount("999"));
        shortestSearchPlan.Should().Contain("ix_products_product_name_trgm").And.NotContain("Seq Scan");

        // Con menos no hay trigrama posible: por eso la API lo rechaza en lugar de recorrer la tabla.
        var unindexablePlan = await ExplainAsync(SearchCount("99"));
        unindexablePlan.Should().Contain("Seq Scan");
        (await Admin.GetAsync("/Products?search=99")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Los descontinuados son una fracción pequeña del catálogo: se cuentan y se listan con su índice parcial.
        var discontinued = await Stack.ScalarAsync<long>("SELECT count(*) FROM products WHERE discontinued");
        discontinued.Should().BeInRange(1, Volume / 5);
        await Timed("Solo descontinuados", async () => (await ListAsync("?discontinued=true")).TotalCount.Should().Be((int)discontinued));

        var discontinuedPagePlan = await ExplainAsync(
            "SELECT id FROM products WHERE discontinued = true ORDER BY created_at DESC, id DESC LIMIT 20");
        discontinuedPagePlan.Should().Contain("ix_products_discontinued_created_at_id").And.NotContain("Seq Scan");

        var discontinuedCountPlan = await ExplainAsync("SELECT count(*) FROM products WHERE discontinued = true");
        discontinuedCountPlan.Should().Contain("ix_products_discontinued_created_at_id").And.NotContain("Seq Scan");
    }

    /// <summary>La misma condición que genera la búsqueda de la API, con su carácter de escape.</summary>
    private static string SearchCount(string text) =>
        $"SELECT count(*) FROM products WHERE product_name ILIKE '%{text}%' ESCAPE '\\' OR quantity_per_unit ILIKE '%{text}%' ESCAPE '\\'";

    private async Task Timed(string label, Func<Task> action)
    {
        var watch = Stopwatch.StartNew();
        await action();
        watch.Stop();
        output.WriteLine($"{label}: {watch.ElapsedMilliseconds} ms");
        watch.Elapsed.Should().BeLessThan(QueryBudget, label);
    }

    private async Task<string> ExplainAsync(string sql)
    {
        var plan = new StringBuilder();
        await using var connection = new NpgsqlConnection(Stack.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"EXPLAIN {sql}", connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            plan.AppendLine(reader.GetString(0));
        }

        output.WriteLine(plan.ToString());
        return plan.ToString();
    }
}
