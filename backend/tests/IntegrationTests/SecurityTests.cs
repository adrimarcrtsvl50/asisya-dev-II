using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using Asisya.Domain.Security;
using Asisya.Infrastructure.Persistence;
using Asisya.Infrastructure.Security;
using Asisya.IntegrationTests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Asisya.IntegrationTests;

public sealed class SecurityTests(StackFixture stack) : IntegrationTest(stack)
{
    private static readonly object ValidProduct = new
    {
        productName = "Rack",
        supplierId = Guid.NewGuid(),
        categoryId = Guid.NewGuid(),
        unitPrice = 10
    };

    [Theory]
    [InlineData("GET", "/Products")]
    [InlineData("GET", "/Category")]
    [InlineData("GET", "/Supplier")]
    [InlineData("POST", "/Category")]
    [InlineData("POST", "/Product")]
    [InlineData("DELETE", "/Products/3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    public async Task Catalog_endpoints_reject_anonymous_requests(string method, string path)
    {
        using var client = Api.Anonymous();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        var response = await client.SendAsync(request);

        var problem = await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
        problem.GetProperty("title").GetString().Should().Be("No autenticado");
        response.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
    }

    [Fact]
    public async Task A_tampered_token_is_rejected()
    {
        using var client = Api.Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Api.TokenFor(Roles.Admin) + "x");

        (await client.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_expired_token_is_rejected()
    {
        var options = Api.Services.GetRequiredService<IOptions<JwtOptions>>();
        var yesterday = new FakeTimeProvider(DateTimeOffset.UtcNow.AddDays(-1));
        var expired = new JwtTokenService(options, yesterday)
            .Create(UserAccount.Create(Guid.NewGuid(), "admin", "x", Roles.Admin, DateTime.UtcNow)).AccessToken;
        using var client = Api.Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired);

        (await client.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_token_signed_for_another_issuer_is_rejected()
    {
        var foreign = Options.Create(new JwtOptions { Key = StackFixture.JwtKey, Issuer = "otro-emisor", Audience = "asisya-pruebas" });
        var token = new JwtTokenService(foreign, TimeProvider.System)
            .Create(UserAccount.Create(Guid.NewGuid(), "admin", "x", Roles.Admin, DateTime.UtcNow)).AccessToken;
        using var client = Api.Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        (await client.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_username_with_wildcard_characters_only_matches_itself()
    {
        const string Username = "ana_perez";
        const string Lookalike = "anaXperez";
        const string Password = "Clave-de-prueba-1";
        const string LookalikePassword = "Clave-de-prueba-2";
        using var client = Api.Anonymous();

        await using (var scope = Api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AsisyaDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            db.Users.Add(UserAccount.Create(Guid.NewGuid(), Lookalike, hasher.Hash(LookalikePassword), Roles.Admin, DateTime.UtcNow));
            db.Users.Add(UserAccount.Create(Guid.NewGuid(), Username, hasher.Hash(Password), Roles.Reader, DateTime.UtcNow));
            await db.SaveChangesAsync();
        }

        try
        {
            var own = await ReadAsync<LoginResponse>(
                await client.PostAsJsonAsync("/Auth/login", new { username = "ANA_PEREZ", password = Password }));
            var borrowed = await client.PostAsJsonAsync("/Auth/login", new { username = Username, password = LookalikePassword });

            own.Username.Should().Be(Username);
            own.Role.Should().Be(Roles.Reader);
            borrowed.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "el guion bajo no es un comodín que alcance a otra cuenta");
        }
        finally
        {
            // La tabla de cuentas se conserva entre pruebas: se retiran las cuentas creadas aquí.
            await Stack.ExecuteAsync($"DELETE FROM users WHERE username IN ('{Username}', '{Lookalike}')");
        }
    }

    [Fact]
    public async Task Login_returns_a_token_that_opens_the_catalog()
    {
        using var client = Api.Anonymous();

        var login = await ReadAsync<LoginResponse>(
            await client.PostAsJsonAsync("/Auth/login", new { username = "ADMIN", password = StackFixture.AdminPassword }));

        login.TokenType.Should().Be("Bearer");
        login.Username.Should().Be("admin");
        login.Role.Should().Be(Roles.Admin);
        login.ExpiresAt.Should().BeAfter(DateTime.UtcNow);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        (await client.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("admin", "clave-incorrecta")]
    [InlineData("no-existe", "Admin123!")]
    public async Task Login_with_bad_credentials_never_says_which_part_failed(string username, string password)
    {
        using var client = Api.Anonymous();

        var response = await client.PostAsJsonAsync("/Auth/login", new { username, password });

        var problem = await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
        problem.GetProperty("detail").GetString().Should().Be("Usuario o contraseña incorrectos.");
    }

    [Fact]
    public async Task Login_without_data_reports_each_missing_field()
    {
        using var client = Api.Anonymous();

        var response = await client.PostAsJsonAsync("/Auth/login", new { });

        var errors = (await ReadProblemAsync(response, HttpStatusCode.BadRequest)).GetProperty("errors");
        errors.GetProperty("username")[0].GetString().Should().Be("El usuario es obligatorio.");
        errors.GetProperty("password")[0].GetString().Should().Be("La contraseña es obligatoria.");
    }

    [Fact]
    public async Task Every_seeded_account_can_sign_in_with_its_role()
    {
        using var client = Api.Anonymous();
        var accounts = new[]
        {
            ("editor", "Editor123!", Roles.Editor),
            ("lector", "Lector123!", Roles.Reader),
            ("servicio", "Servicio123!", Roles.Service)
        };

        foreach (var (username, password, role) in accounts)
        {
            var login = await ReadAsync<LoginResponse>(await client.PostAsJsonAsync("/Auth/login", new { username, password }));
            login.Role.Should().Be(role);
        }
    }

    [Fact]
    public async Task A_reader_can_query_but_cannot_write_or_load()
    {
        using var reader = Reader();

        (await reader.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.GetAsync("/Category")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.GetAsync("/Supplier")).StatusCode.Should().Be(HttpStatusCode.OK);

        var forbidden = new[]
        {
            await reader.PostAsJsonAsync("/Category", new { name = "REDES" }),
            await reader.PostAsJsonAsync("/Products", ValidProduct),
            await reader.PutAsJsonAsync($"/Products/{Guid.NewGuid()}", ValidProduct),
            await reader.DeleteAsync($"/Products/{Guid.NewGuid()}"),
            await reader.PostAsJsonAsync("/Product", new { count = 1 }),
            await reader.PostAsJsonAsync("/Product/batch", new { items = Array.Empty<object>() }),
            await reader.GetAsync($"/Product/jobs/{Guid.NewGuid()}")
        };

        foreach (var response in forbidden)
        {
            var problem = await ReadProblemAsync(response, HttpStatusCode.Forbidden);
            problem.GetProperty("title").GetString().Should().Be("Acceso denegado");
        }
    }

    [Fact]
    public async Task An_editor_can_write_but_cannot_run_bulk_loads()
    {
        using var editor = Editor();

        var category = await CreateCategoryAsync("REDES", editor);
        var created = await editor.PostAsJsonAsync("/Products", new
        {
            productName = "Switch 48 puertos",
            supplierId = await FirstSupplierIdAsync(),
            categoryId = category.Id,
            unitPrice = 900
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await editor.PostAsJsonAsync("/Product", new { count = 1 })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_service_account_can_run_bulk_loads_but_cannot_edit_single_products()
    {
        await CreateDefaultCategoriesAsync();
        using var service = Service();

        var load = await ReadAsync<BulkOperationResponseDto>(await service.PostAsJsonAsync("/Product", new { count = 10 }));

        load.InsertedCount.Should().Be(10);
        (await service.GetAsync("/Products")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await service.PostAsJsonAsync("/Products", ValidProduct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await service.DeleteAsync($"/Products/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Login_attempts_are_limited_per_client_address()
    {
        await using var limited = Stack.CreateFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:Login:PermitLimit"] = "3",
            ["RateLimiting:Login:WindowSeconds"] = "60"
        });
        using var client = limited.Anonymous();

        async Task<HttpResponseMessage> AttemptFrom(string address)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/Auth/login");
            request.Headers.Add(ApiFactory.ClientIpHeader, address);
            request.Content = JsonContent.Create(new { username = "admin", password = "incorrecta" });
            return await client.SendAsync(request);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            (await AttemptFrom("203.0.113.10")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var blocked = await AttemptFrom("203.0.113.10");
        var problem = await ReadProblemAsync(blocked, HttpStatusCode.TooManyRequests);
        problem.GetProperty("title").GetString().Should().Be("Demasiadas solicitudes");
        problem.GetProperty("type").GetString().Should().Be("https://tools.ietf.org/html/rfc6585#section-4");
        blocked.Headers.RetryAfter.Should().NotBeNull();

        (await AttemptFrom("203.0.113.99")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "otra dirección tiene su propio cupo");
    }

    [Fact]
    public async Task Bulk_loads_are_limited_per_user()
    {
        await CreateDefaultCategoriesAsync();
        await using var limited = Stack.CreateFactory(new Dictionary<string, string?> { ["RateLimiting:Bulk:PermitLimit"] = "2" });
        using var first = limited.ClientFor(Roles.Admin, "ana");
        using var second = limited.ClientFor(Roles.Admin, "luis");

        (await first.PostAsJsonAsync("/Product", new { count = 1 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await first.PostAsJsonAsync("/Product", new { count = 1 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await first.PostAsJsonAsync("/Product", new { count = 1 })).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await second.PostAsJsonAsync("/Product", new { count = 1 })).StatusCode.Should().Be(HttpStatusCode.OK, "el cupo es por usuario");
    }

    [Fact]
    public async Task Responses_carry_security_headers_and_a_correlation_id()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Products");
        request.Headers.Add("X-Correlation-Id", "pedido-42");

        var response = await Admin.SendAsync(request);
        var generated = await Admin.GetAsync("/Products");

        response.Headers.GetValues("X-Correlation-Id").Should().Equal("pedido-42");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        response.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("default-src 'none'");
        response.Headers.GetValues("X-Instance-Id").Single().Should().NotBeNullOrWhiteSpace();
        generated.Headers.GetValues("X-Correlation-Id").Single().Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task An_unsafe_correlation_id_is_replaced_and_errors_report_the_one_in_use()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/Products/{Guid.NewGuid()}");
        request.Headers.Add("X-Correlation-Id", "<script>alert(1)</script>");

        var response = await Admin.SendAsync(request);

        var problem = await ReadProblemAsync(response, HttpStatusCode.NotFound);
        var correlationId = response.Headers.GetValues("X-Correlation-Id").Single();
        correlationId.Should().MatchRegex("^[0-9a-f]{32}$");
        problem.GetProperty("correlationId").GetString().Should().Be(correlationId);
    }
}
