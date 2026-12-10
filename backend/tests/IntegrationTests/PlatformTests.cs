using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Asisya.Application.Dtos;
using Asisya.Domain.Security;
using Asisya.Infrastructure.Persistence;
using Asisya.IntegrationTests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Asisya.IntegrationTests;

/// <summary>Varias instancias de la API sobre la misma base y el mismo Redis, como en un despliegue con réplicas.</summary>
public sealed class MultiInstanceTests(StackFixture stack) : IntegrationTest(stack)
{
    [Fact]
    public async Task A_write_on_one_instance_is_visible_on_the_others_at_once()
    {
        await using var replica = Stack.CreateFactory();
        using var replicaClient = replica.Admin();
        var category = await CreateCategoryAsync("CLOUD");

        (await ListWithAsync(replicaClient, "")).TotalCount.Should().Be(0, "la réplica guarda esta página en la caché compartida");
        var product = await CreateProductAsync(category.Id);
        (await ListWithAsync(replicaClient, "")).TotalCount.Should().Be(1, "la escritura en la otra instancia invalidó la caché");

        (await replicaClient.DeleteAsync($"/Products/{product.ProductId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync("")).TotalCount.Should().Be(0);
        (await Admin.GetAsync($"/Products/{product.ProductId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Categories_created_on_one_instance_appear_on_the_others()
    {
        await using var replica = Stack.CreateFactory();
        using var replicaClient = replica.Admin();

        (await ReadAsync<List<CategoryDto>>(await replicaClient.GetAsync("/Category"))).Should().BeEmpty();
        await CreateCategoryAsync("SERVIDORES");

        (await ReadAsync<List<CategoryDto>>(await replicaClient.GetAsync("/Category"))).Should().ContainSingle();
    }

    [Fact]
    public async Task A_token_issued_by_one_instance_is_accepted_by_the_others()
    {
        await using var replica = Stack.CreateFactory();
        using var client = replica.Anonymous();
        client.DefaultRequestHeaders.Authorization = new("Bearer", Api.TokenFor(Roles.Reader));

        (await client.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_api_keeps_answering_when_redis_is_down_and_reports_itself_as_degraded()
    {
        await using var withoutRedis = Stack.CreateFactory(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = "localhost:1,connectTimeout=300"
        });
        using var client = withoutRedis.Admin();
        var category = await CreateCategoryAsync("CLOUD");
        await CreateProductAsync(category.Id);

        var list = await ListWithAsync(client, "");
        var health = await ReadAsync<JsonElement>(await client.GetAsync("/health/ready"));

        list.TotalCount.Should().Be(1);
        health.GetProperty("status").GetString().Should().Be("Degraded");
        health.GetProperty("checks").EnumerateArray().Single(check => check.GetProperty("name").GetString() == "cache")
            .GetProperty("status").GetString().Should().Be("Degraded");
    }

    [Fact]
    public async Task A_single_instance_can_run_with_the_in_memory_cache()
    {
        await using var single = Stack.CreateFactory(new Dictionary<string, string?> { ["Cache:Provider"] = "Memory" });
        using var client = single.Admin();
        var category = await CreateCategoryAsync("CLOUD", client);

        (await ListWithAsync(client, "")).TotalCount.Should().Be(0);
        var created = await client.PostAsJsonAsync("/Products", new
        {
            productName = "Nodo local",
            supplierId = await FirstSupplierIdAsync(),
            categoryId = category.Id,
            unitPrice = 5
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await ListWithAsync(client, "")).TotalCount.Should().Be(1);
    }
}

public sealed class PlatformTests(StackFixture stack) : IntegrationTest(stack)
{
    [Fact]
    public async Task Liveness_does_not_depend_on_the_database_and_readiness_does()
    {
        using var anonymous = Api.Anonymous();

        var live = await ReadAsync<JsonElement>(await anonymous.GetAsync("/health/live"));
        var ready = await ReadAsync<JsonElement>(await anonymous.GetAsync("/health/ready"));
        var alias = await ReadAsync<JsonElement>(await anonymous.GetAsync("/health"));

        live.GetProperty("status").GetString().Should().Be("Healthy");
        live.GetProperty("checks").GetArrayLength().Should().Be(0);
        ready.GetProperty("status").GetString().Should().Be("Healthy");
        ready.GetProperty("checks").EnumerateArray().Select(check => check.GetProperty("name").GetString()).Should().BeEquivalentTo("database", "cache");
        alias.GetProperty("checks").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task An_instance_is_not_ready_until_the_migration_step_has_run()
    {
        const string PendingDatabase = "asisya_sin_migrar";
        await Stack.ExecuteAsync($"DROP DATABASE IF EXISTS {PendingDatabase} WITH (FORCE)");
        await Stack.ExecuteAsync($"CREATE DATABASE {PendingDatabase}");
        var connectionString = new NpgsqlConnectionStringBuilder(Stack.ConnectionString) { Database = PendingDatabase, Pooling = false }.ToString();

        await using var replica = Stack.CreateFactory(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Database:MigrateOnStartup"] = "false"
        });
        using var anonymous = replica.Anonymous();

        var before = await anonymous.GetAsync("/health/ready");
        before.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await before.Content.ReadAsStringAsync()).Should().Contain("migraciones pendientes");
        (await anonymous.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK, "el proceso está vivo aunque aún no deba recibir tráfico");

        var options = new DbContextOptionsBuilder<AsisyaDbContext>().UseNpgsql(connectionString).Options;
        await using (var migrator = new AsisyaDbContext(options))
        {
            await migrator.Database.MigrateAsync();
        }

        (await anonymous.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task Responses_are_compressed_when_the_client_accepts_it(string encoding)
    {
        await CreateDefaultCategoriesAsync();
        await GenerateAsync(200);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Products?pageSize=100");
        request.Headers.AcceptEncoding.ParseAdd(encoding);

        var response = await Admin.SendAsync(request);
        await using var compressed = await response.Content.ReadAsStreamAsync();
        await using Stream decoded = encoding == "br"
            ? new BrotliStream(compressed, CompressionMode.Decompress)
            : new GZipStream(compressed, CompressionMode.Decompress);
        var page = await JsonSerializer.DeserializeAsync<PagedResultDto<ProductListItemDto>>(decoded, Json);

        response.Content.Headers.ContentEncoding.Should().Equal(encoding);
        page!.Items.Should().HaveCount(100);
    }

    [Fact]
    public async Task A_compressed_detail_keeps_its_entity_tag()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var product = await CreateProductAsync(category.Id);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/Products/{product.ProductId}");
        request.Headers.AcceptEncoding.ParseAdd("gzip");

        var response = await Admin.SendAsync(request);

        response.Content.Headers.ContentEncoding.Should().Equal("gzip");
        response.Headers.ETag!.Tag.Should().Be($"\"{product.Version}\"");
        response.Headers.ETag.IsWeak.Should().BeFalse();
    }

    [Fact]
    public async Task The_published_contract_has_one_route_per_operation_and_documents_security_and_versioning()
    {
        using var anonymous = Api.Anonymous();

        var document = await ReadAsync<JsonElement>(await anonymous.GetAsync("/swagger/v1/swagger.json"));
        var paths = document.GetProperty("paths").EnumerateObject().Select(path => path.Name).ToList();
        var raw = document.GetRawText();

        paths.Should().BeEquivalentTo(
            "/Auth/login", "/Category", "/Category/{id}", "/Category/{id}/picture",
            "/Product", "/Product/batch", "/Product/jobs/{id}", "/Products", "/Products/{id}", "/Supplier");
        raw.Should().Contain("X-Api-Version").And.Contain("bearer").And.Contain("application/problem+json")
            .And.NotContain("text/json").And.NotContain("text/plain");
        document.GetProperty("components").GetProperty("schemas").GetProperty("GenerateProductsRequestDto")
            .GetProperty("properties").EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo("count", "categories", "mode");
    }

    [Fact]
    public async Task Swagger_is_hidden_in_production_unless_it_is_enabled_on_purpose()
    {
        await using var hidden = Stack.CreateFactory(environment: "Production");
        await using var enabled = Stack.CreateFactory(new Dictionary<string, string?> { ["Swagger:Enabled"] = "true" }, "Production");
        using var hiddenClient = hidden.Anonymous();
        using var enabledClient = enabled.Anonymous();

        (await hiddenClient.GetAsync("/swagger/v1/swagger.json")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await hiddenClient.GetAsync("/swagger/index.html")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await enabledClient.GetAsync("/swagger/v1/swagger.json")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await hiddenClient.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Production_does_not_start_without_a_signing_key()
    {
        await using var misconfigured = Stack.CreateFactory(new Dictionary<string, string?> { ["Jwt:Key"] = "" }, "Production");

        var start = () => misconfigured.CreateClient();

        start.Should().Throw<Exception>().Which.ToString().Should().Contain("Jwt:Key es obligatoria");
    }

    [Fact]
    public async Task The_schema_has_every_table_of_the_diagram_and_the_expected_indexes()
    {
        var tables = await ColumnAsync("SELECT tablename FROM pg_tables WHERE schemaname = 'public'");
        var indexes = await ColumnAsync("SELECT indexname FROM pg_indexes WHERE schemaname = 'public'");
        var employeeColumns = await ColumnAsync("SELECT column_name FROM information_schema.columns WHERE table_name = 'employees'");

        tables.Should().Contain([
            "categories", "suppliers", "products", "customers", "employees", "shippers", "orders", "order_details", "users", "bulk_jobs"]);
        indexes.Should().Contain([
            "ix_products_created_at_id", "ix_products_unit_price_id", "ix_products_units_in_stock_id", "ix_products_product_name_id",
            "ix_products_product_name_trgm", "ix_products_quantity_per_unit_trgm", "ix_products_discontinued_created_at_id",
            "ux_categories_name_lower",
            "ix_suppliers_company_name", "ix_suppliers_postal_code",
            "ix_customers_city", "ix_customers_company_name", "ix_customers_postal_code", "ix_customers_region",
            "ix_employees_last_name", "ix_employees_postal_code",
            "ix_orders_order_date", "ix_orders_shipped_date", "ix_orders_ship_postal_code",
            "ix_bulk_jobs_pending"]);
        indexes.Should().NotContain("IX_products_discontinued");
        employeeColumns.Should().Contain("title_of_courtesy");
        (await ColumnAsync("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_bulk_jobs_pending'"))
            .Should().ContainSingle().Which.Should().Contain("ARRAY[0, 1, 4]", "el trabajador busca los trabajos en cola, en curso o cargados");
        (await ColumnAsync("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_products_discontinued_created_at_id'"))
            .Should().ContainSingle().Which.Should().EndWith("WHERE discontinued");
    }

    [Fact]
    public async Task The_seed_creates_one_account_per_role_with_hashed_passwords_and_two_suppliers()
    {
        var accounts = await ColumnAsync("SELECT username || ':' || role FROM users ORDER BY username");
        var hashes = await ColumnAsync("SELECT password_hash FROM users");

        accounts.Should().Equal("admin:Admin", "editor:Editor", "lector:Reader", "servicio:Service");
        hashes.Should().OnlyContain(hash => hash.Length > 40 && !hash.Contains("123", StringComparison.Ordinal));
        (await Stack.ScalarAsync<long>("SELECT count(*) FROM suppliers")).Should().Be(2);
    }

    [Fact]
    public async Task A_database_created_by_the_previous_version_upgrades_without_losing_data()
    {
        const string LegacyDatabase = "asisya_anterior";
        await Stack.ExecuteAsync($"DROP DATABASE IF EXISTS {LegacyDatabase} WITH (FORCE)");
        await Stack.ExecuteAsync($"CREATE DATABASE {LegacyDatabase}");
        var connectionString = new NpgsqlConnectionStringBuilder(Stack.ConnectionString) { Database = LegacyDatabase, Pooling = false }.ToString();
        var options = new DbContextOptionsBuilder<AsisyaDbContext>().UseNpgsql(connectionString).Options;

        await using (var legacy = new AsisyaDbContext(options))
        {
            await legacy.GetService<IMigrator>().MigrateAsync("CatalogIndexes");
            await legacy.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO categories (id, name, description, picture, picture_content_type, created_at)
                VALUES ('aaaaaaaa-0000-0000-0000-000000000001', 'SERVIDORES', 'Antigua', decode('3c7376672f3e', 'hex'), 'image/svg+xml', now());
                INSERT INTO suppliers (id, company_name, contact_name, city, country)
                VALUES ('bbbbbbbb-0000-0000-0000-000000000001', 'Andes Rack', 'Laura', 'Bogotá', 'Colombia');
                INSERT INTO products (id, product_name, supplier_id, category_id, quantity_per_unit, unit_price, units_in_stock, units_on_order, reorder_level, discontinued, created_at)
                VALUES ('cccccccc-0000-0000-0000-000000000001', 'ProLiant antiguo', 'bbbbbbbb-0000-0000-0000-000000000001', 'aaaaaaaa-0000-0000-0000-000000000001', '1U', 100, 1, 0, 0, false, now());
                """);
        }

        await using var upgraded = new AsisyaDbContext(options);
        await upgraded.Database.MigrateAsync();

        var product = await upgraded.Products.Include(item => item.Category).SingleAsync();
        product.ProductName.Should().Be("ProLiant antiguo");
        product.Category.Name.Should().Be("SERVIDORES");
        product.Version.Should().BeGreaterThan(0u);
        (await upgraded.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await upgraded.Database.GetAppliedMigrationsAsync()).Should().HaveCount(4);
    }

    private async Task<List<string>> ColumnAsync(string sql)
    {
        var values = new List<string>();
        await using var connection = new NpgsqlConnection(Stack.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
