using System.Net;
using System.Net.Http.Json;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.IntegrationTests.Support;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Asisya.IntegrationTests;

public sealed class BulkLoadTests(StackFixture stack) : IntegrationTest(stack)
{
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);
    private static readonly string[] OnlyNetworks = ["redes"];

    private static Product NewProduct(string name, Guid supplierId, Guid categoryId) =>
        Product.Create(
            Guid.NewGuid(),
            new ProductData { ProductName = name, SupplierId = supplierId, CategoryId = categoryId, QuantityPerUnit = "1U", UnitPrice = 10, UnitsInStock = 1 },
            DateTime.UtcNow);

    [Fact]
    public async Task Generation_requires_the_categories_to_be_created_through_the_api_first()
    {
        var withoutAny = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product", new { count = 5 }), HttpStatusCode.BadRequest);
        await CreateCategoryAsync("CLOUD");
        var withoutServers = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product", new { count = 5 }), HttpStatusCode.BadRequest);

        withoutAny.GetProperty("detail").GetString().Should()
            .Be("No es posible generar los productos porque aún no existen las categorías SERVIDORES y CLOUD. Créalas antes de continuar.");
        withoutServers.GetProperty("detail").GetString().Should()
            .Be("No es posible generar los productos porque aún no existe la categoría SERVIDORES. Créala antes de continuar.");
        (await CountProductsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Sync_generation_inserts_everything_and_splits_it_between_both_categories()
    {
        var (servers, cloud) = await CreateDefaultCategoriesAsync();

        var result = await GenerateAsync(5000);

        result.Status.Should().Be("Completed");
        result.RequestedCount.Should().Be(5000);
        result.InsertedCount.Should().Be(5000);
        result.Strategy.Should().Be("postgresql-binary-copy");
        result.JobId.Should().BeNull();
        (await Stack.ScalarAsync<long>($"SELECT count(*) FROM products WHERE category_id = '{servers.Id}'")).Should().Be(2500);
        (await Stack.ScalarAsync<long>($"SELECT count(*) FROM products WHERE category_id = '{cloud.Id}'")).Should().Be(2500);
        (await Stack.ScalarAsync<long>("SELECT count(DISTINCT supplier_id) FROM products")).Should().Be(2);
    }

    [Fact]
    public async Task Generation_can_target_other_categories()
    {
        var networks = await CreateCategoryAsync("REDES");

        var response = await Admin.PostAsJsonAsync("/Product", new { count = 30, categories = OnlyNetworks });

        (await ReadAsync<BulkOperationResponseDto>(response)).InsertedCount.Should().Be(30);
        (await ListAsync($"?categoryId={networks.Id}")).TotalCount.Should().Be(30);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100_001)]
    public async Task Generation_rejects_counts_outside_the_limits(int count)
    {
        await CreateDefaultCategoriesAsync();

        var problem = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product", new { count }), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").GetProperty("count")[0].GetString().Should().Be("La cantidad debe estar entre 1 y 100000.");
    }

    [Fact]
    public async Task Generation_rejects_an_unknown_mode()
    {
        var problem = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product", new { count = 5, mode = "despues" }), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").GetProperty("mode")[0].GetString().Should().Be("El modo debe ser sync o async.");
    }

    [Fact]
    public async Task Batch_inserts_the_given_products()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var supplierId = await FirstSupplierIdAsync();
        var items = Enumerable.Range(1, 3).Select(index => new
        {
            productName = $"Nodo {index}",
            supplierId,
            categoryId = category.Id,
            unitPrice = 10 * index
        });

        var result = await ReadAsync<BulkOperationResponseDto>(await Admin.PostAsJsonAsync("/Product/batch", new { items }));

        result.InsertedCount.Should().Be(3);
        (await ListAsync("?sortBy=name&descending=false")).Items.Select(item => item.ProductName).Should().Equal("Nodo 1", "Nodo 2", "Nodo 3");
    }

    [Fact]
    public async Task Batch_is_all_or_nothing_and_points_to_the_item_that_fails()
    {
        var category = await CreateCategoryAsync("CLOUD");
        var supplierId = await FirstSupplierIdAsync();
        var items = new object[]
        {
            new { productName = "Nodo válido", supplierId, categoryId = category.Id, unitPrice = 10 },
            new { productName = "Nodo inválido", supplierId, categoryId = category.Id, unitPrice = -1 }
        };

        var problem = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product/batch", new { items }), HttpStatusCode.BadRequest);

        problem.GetProperty("errors").GetProperty("items[1].unitPrice")[0].GetString().Should().Be("El precio no puede ser negativo.");
        (await CountProductsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Batch_rejects_an_empty_list_and_unknown_references()
    {
        var supplierId = await FirstSupplierIdAsync();
        var orphan = new[] { new { productName = "Huérfano", supplierId, categoryId = Guid.NewGuid(), unitPrice = 1 } };

        var empty = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product/batch", new { items = Array.Empty<object>() }), HttpStatusCode.BadRequest);
        var unknown = await ReadProblemAsync(await Admin.PostAsJsonAsync("/Product/batch", new { items = orphan }), HttpStatusCode.BadRequest);

        empty.GetProperty("errors").GetProperty("items")[0].GetString().Should().Be("El lote debe tener entre 1 y 5000 productos.");
        unknown.GetProperty("errors").GetProperty("items.categoryId")[0].GetString().Should().Contain("no existe");
    }

    [Fact]
    public async Task A_load_that_fails_halfway_leaves_no_rows_behind()
    {
        var (servers, _) = await CreateDefaultCategoriesAsync();
        var supplierId = await FirstSupplierIdAsync();
        var writer = Api.Services.GetRequiredService<IProductBulkWriter>();

        IEnumerable<Product> FailsAfter(int rows)
        {
            for (var index = 0; index < rows; index++)
            {
                yield return NewProduct($"Producto {index}", supplierId, servers.Id);
            }

            throw new InvalidOperationException("fallo a mitad de la carga");
        }

        var act = () => writer.WriteAsync(FailsAfter(2000), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await CountProductsAsync()).Should().Be(0, "la carga es una sola transacción");
    }

    [Fact]
    public async Task A_load_that_breaks_a_reference_is_rolled_back_and_reported_as_a_conflict()
    {
        var (servers, _) = await CreateDefaultCategoriesAsync();
        var supplierId = await FirstSupplierIdAsync();
        var writer = Api.Services.GetRequiredService<IProductBulkWriter>();
        Product[] products =
        [
            NewProduct("Válido", supplierId, servers.Id),
            NewProduct("Sin categoría real", supplierId, Guid.NewGuid())
        ];

        var act = () => writer.WriteAsync(products, CancellationToken.None);

        await act.Should().ThrowAsync<ConflictException>();
        (await CountProductsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Async_generation_is_queued_here_and_completed_by_another_instance()
    {
        await CreateDefaultCategoriesAsync();
        (await ListAsync("")).TotalCount.Should().Be(0);
        await using var worker = Stack.CreateFactory(new Dictionary<string, string?> { ["BulkJobs:WorkerEnabled"] = "true" });
        _ = worker.Services;
        using var service = Api.ClientFor(Asisya.Domain.Security.Roles.Service, "proceso-nocturno");

        var accepted = await service.PostAsJsonAsync("/Product", new { count = 3000, mode = "async" });
        var queued = await ReadAsync<BulkOperationResponseDto>(accepted, HttpStatusCode.Accepted);

        queued.Status.Should().Be("Queued");
        queued.InsertedCount.Should().Be(0);
        accepted.Headers.Location!.OriginalString.Should().Be($"/Product/jobs/{queued.JobId}");

        var job = await WaitForJobAsync(accepted.Headers.Location);

        job.Status.Should().Be(nameof(BulkJobStatus.Completed));
        job.RequestedCount.Should().Be(3000);
        job.InsertedCount.Should().Be(3000);
        job.Attempts.Should().Be(1);
        job.RequestedBy.Should().Be("proceso-nocturno");
        job.Error.Should().BeNull();
        job.StartedAt.Should().NotBeNull();
        job.FinishedAt.Should().NotBeNull().And.BeOnOrAfter(job.StartedAt!.Value);
        (await CountProductsAsync()).Should().Be(3000);
        (await ListAsync("")).TotalCount.Should().Be(3000, "la instancia que terminó el trabajo invalidó la caché compartida");
    }

    [Fact]
    public async Task Async_generation_fails_fast_when_the_categories_are_missing()
    {
        var response = await Admin.PostAsJsonAsync("/Product", new { count = 10, mode = "async" });

        await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        (await Stack.ScalarAsync<long>("SELECT count(*) FROM bulk_jobs")).Should().Be(0);
    }

    [Fact]
    public async Task A_job_that_can_no_longer_run_ends_as_failed_with_the_reason()
    {
        await CreateDefaultCategoriesAsync();
        var queued = await ReadAsync<BulkOperationResponseDto>(
            await Admin.PostAsJsonAsync("/Product", new { count = 100, mode = "async" }), HttpStatusCode.Accepted);
        await Stack.ExecuteAsync("DELETE FROM categories");
        await using var worker = Stack.CreateFactory(new Dictionary<string, string?> { ["BulkJobs:WorkerEnabled"] = "true" });
        _ = worker.Services;

        var job = await WaitForJobAsync(new Uri($"/Product/jobs/{queued.JobId}", UriKind.Relative));

        job.Status.Should().Be(nameof(BulkJobStatus.Failed));
        job.Error.Should().Contain("aún no existe");
        job.InsertedCount.Should().Be(0);
        (await CountProductsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task An_unknown_job_is_not_found()
    {
        var problem = await ReadProblemAsync(await Admin.GetAsync($"/Product/jobs/{Guid.NewGuid()}"), HttpStatusCode.NotFound);

        problem.GetProperty("detail").GetString().Should().Be("El trabajo de carga no existe.");
    }

    [Fact]
    public async Task Competing_instances_never_take_the_same_job()
    {
        var jobId = await EnqueueAsync(100);

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ClaimAsync()));

        claims.Where(job => job is not null).Should().ContainSingle().Which!.Id.Should().Be(jobId);
    }

    [Fact]
    public async Task Jobs_are_taken_in_arrival_order_and_one_per_claim()
    {
        var first = await EnqueueAsync(10);
        var second = await EnqueueAsync(20);

        (await ClaimAsync())!.Id.Should().Be(first);
        (await ClaimAsync())!.Id.Should().Be(second);
        (await ClaimAsync()).Should().BeNull();
    }

    [Fact]
    public async Task A_holder_that_lost_its_lease_cannot_complete_the_job_and_inserts_nothing()
    {
        var jobId = await EnqueueAsync(50);
        var (categories, supplierIds) = await TargetsAsync();
        var writer = Api.Services.GetRequiredService<IProductBulkWriter>();

        var slowHolder = await ClaimAsync();
        await Stack.ExecuteAsync("UPDATE bulk_jobs SET locked_until = now() - interval '1 second'");
        var newHolder = await ClaimAsync();

        newHolder!.Id.Should().Be(jobId);
        newHolder.Attempts.Should().Be(2);
        newHolder.LeaseToken.Should().NotBe(slowHolder!.LeaseToken!.Value);

        var late = await writer.WriteForJobAsync(
            jobId, slowHolder.LeaseToken!.Value, RandomProductFactory.Generate(50, categories, supplierIds, DateTime.UtcNow), CancellationToken.None);
        late.Committed.Should().BeFalse();
        (await CountProductsAsync()).Should().Be(0, "quien perdió el trabajo no puede dejar una carga duplicada");

        var onTime = await writer.WriteForJobAsync(
            jobId, newHolder.LeaseToken!.Value, RandomProductFactory.Generate(50, categories, supplierIds, DateTime.UtcNow), CancellationToken.None);
        onTime.Committed.Should().BeTrue();
        onTime.Inserted.Should().Be(50);

        var job = await FindJobAsync(jobId);
        job.Status.Should().Be(BulkJobStatus.Loaded, "las filas están guardadas, pero el trabajo aún no se ha cerrado");
        job.InsertedCount.Should().Be(50);
        job.FinishedAt.Should().BeNull();
        (await CountProductsAsync()).Should().Be(50);
    }

    [Fact]
    public async Task Closing_a_loaded_job_records_the_moment_it_really_ended()
    {
        var jobId = await EnqueueAsync(50);
        var (categories, supplierIds) = await TargetsAsync();
        var writer = Api.Services.GetRequiredService<IProductBulkWriter>();
        using var scope = Api.Services.CreateScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IBulkJobRepository>();

        var holder = (await ClaimAsync())!;
        await writer.WriteForJobAsync(
            jobId, holder.LeaseToken!.Value, RandomProductFactory.Generate(50, categories, supplierIds, DateTime.UtcNow), CancellationToken.None);
        var loadedAt = await Stack.ScalarAsync<DateTime>("SELECT clock_timestamp()");

        (await jobs.MarkCompletedAsync(jobId, CancellationToken.None)).Should().BeTrue();
        (await jobs.MarkCompletedAsync(jobId, CancellationToken.None)).Should().BeFalse("cerrarlo dos veces no cambia nada");

        var job = await FindJobAsync(jobId);
        job.Status.Should().Be(BulkJobStatus.Completed);
        job.LeaseToken.Should().BeNull();
        job.LockedUntil.Should().BeNull();
        job.StartedAt.Should().NotBeNull();
        job.FinishedAt.Should().NotBeNull().And.BeOnOrAfter(loadedAt, "la hora de fin se toma al cerrar, no al empezar la carga");
    }

    [Fact]
    public async Task A_job_is_not_shown_as_completed_until_its_rows_can_be_read_everywhere()
    {
        var jobId = await EnqueueAsync(40);
        var (categories, supplierIds) = await TargetsAsync();
        var writer = Api.Services.GetRequiredService<IProductBulkWriter>();
        (await ListAsync("")).TotalCount.Should().Be(0, "esta lectura deja la página en la caché compartida");

        // El titular guarda las filas y desaparece antes de cerrar el trabajo.
        var holder = (await ClaimAsync())!;
        await writer.WriteForJobAsync(
            jobId, holder.LeaseToken!.Value, RandomProductFactory.Generate(40, categories, supplierIds, DateTime.UtcNow), CancellationToken.None);

        (await CountProductsAsync()).Should().Be(40);
        var pending = await ReadAsync<BulkJobDto>(await Admin.GetAsync($"/Product/jobs/{jobId}"));
        pending.Status.Should().Be(nameof(BulkJobStatus.Running), "mientras la caché pueda servir páginas viejas, el trabajo sigue en curso");
        pending.FinishedAt.Should().BeNull();
        (await ClaimAsync()).Should().BeNull("su titular sigue teniendo el arrendamiento");

        // Vence el arrendamiento y otra instancia lo retoma: lo cierra sin volver a cargar.
        await Stack.ExecuteAsync("UPDATE bulk_jobs SET locked_until = now() - interval '1 second'");
        using (var scope = Api.Services.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<IBulkJobProcessor>();
            (await processor.ProcessNextAsync(CancellationToken.None)).Should().BeTrue();
            (await processor.ProcessNextAsync(CancellationToken.None)).Should().BeFalse("no queda nada pendiente");
        }

        var closed = await ReadAsync<BulkJobDto>(await Admin.GetAsync($"/Product/jobs/{jobId}"));
        closed.Status.Should().Be(nameof(BulkJobStatus.Completed));
        closed.InsertedCount.Should().Be(40);
        closed.Attempts.Should().Be(1, "cerrar un trabajo ya cargado no gasta un intento");
        (await CountProductsAsync()).Should().Be(40, "la carga no se repite");
        (await ListAsync("")).TotalCount.Should().Be(40, "al verlo completado, la caché ya no sirve la página anterior");
    }

    [Fact]
    public async Task A_loaded_job_is_closed_even_if_it_had_used_all_its_attempts()
    {
        var jobId = await EnqueueAsync(10);
        await Stack.ExecuteAsync(
            "UPDATE bulk_jobs SET status = 4, attempts = 3, inserted_count = 10, lease_token = gen_random_uuid(), locked_until = now() - interval '1 second'");

        var claimed = await ClaimAsync();

        claimed!.Id.Should().Be(jobId);
        claimed.Status.Should().Be(BulkJobStatus.Loaded, "sus filas están guardadas: no puede darse por fallido");
        claimed.Attempts.Should().Be(3);
        (await FindJobAsync(jobId)).Error.Should().BeNull();
    }

    [Fact]
    public async Task A_job_abandoned_after_its_last_attempt_is_marked_as_failed()
    {
        var jobId = await EnqueueAsync(10);
        await Stack.ExecuteAsync(
            "UPDATE bulk_jobs SET status = 1, attempts = 3, lease_token = gen_random_uuid(), locked_until = now() - interval '1 second'");

        (await ClaimAsync()).Should().BeNull();

        var job = await FindJobAsync(jobId);
        job.Status.Should().Be(BulkJobStatus.Failed);
        job.Error.Should().Be("Se agotaron los reintentos del trabajo.");
        job.FinishedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Releasing_a_job_returns_it_to_the_queue_and_may_refund_the_attempt()
    {
        var jobId = await EnqueueAsync(10);
        using var scope = Api.Services.CreateScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IBulkJobRepository>();

        var first = (await ClaimAsync())!;
        (await jobs.ReleaseAsync(jobId, Guid.NewGuid(), refundAttempt: true, CancellationToken.None)).Should().BeFalse("no es el titular");
        (await jobs.ReleaseAsync(jobId, first.LeaseToken!.Value, refundAttempt: true, CancellationToken.None)).Should().BeTrue();
        (await FindJobAsync(jobId)).Should().Match<BulkJob>(job => job.Status == BulkJobStatus.Queued && job.Attempts == 0 && job.LeaseToken == null);

        var second = (await ClaimAsync())!;
        (await jobs.ReleaseAsync(jobId, second.LeaseToken!.Value, refundAttempt: false, CancellationToken.None)).Should().BeTrue();
        (await FindJobAsync(jobId)).Attempts.Should().Be(1);
    }

    [Fact]
    public async Task Only_the_holder_can_mark_a_job_as_failed()
    {
        var jobId = await EnqueueAsync(10);
        using var scope = Api.Services.CreateScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IBulkJobRepository>();
        var claimed = (await ClaimAsync())!;

        (await jobs.MarkFailedAsync(jobId, Guid.NewGuid(), "intruso", CancellationToken.None)).Should().BeFalse();
        (await jobs.MarkFailedAsync(jobId, claimed.LeaseToken!.Value, "sin proveedores", CancellationToken.None)).Should().BeTrue();

        var job = await FindJobAsync(jobId);
        job.Status.Should().Be(BulkJobStatus.Failed);
        job.Error.Should().Be("sin proveedores");
    }

    private async Task<Guid> EnqueueAsync(int count)
    {
        if (await Stack.ScalarAsync<long>("SELECT count(*) FROM categories") == 0)
        {
            await CreateDefaultCategoriesAsync();
        }

        var response = await Admin.PostAsJsonAsync("/Product", new { count, mode = "async" });
        return (await ReadAsync<BulkOperationResponseDto>(response, HttpStatusCode.Accepted)).JobId!.Value;
    }

    private async Task<BulkJob?> ClaimAsync()
    {
        using var scope = Api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IBulkJobRepository>().TryClaimNextAsync(Lease, 3, CancellationToken.None);
    }

    private async Task<BulkJob> FindJobAsync(Guid id)
    {
        using var scope = Api.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IBulkJobRepository>().FindAsync(id, CancellationToken.None))!;
    }

    private async Task<(IReadOnlyList<CategorySummary> Categories, IReadOnlyList<Guid> SupplierIds)> TargetsAsync()
    {
        using var scope = Api.Services.CreateScope();
        var categories = await scope.ServiceProvider.GetRequiredService<ICategoryRepository>().ListAsync(CancellationToken.None);
        var suppliers = await scope.ServiceProvider.GetRequiredService<ISupplierRepository>().ListIdsAsync(CancellationToken.None);
        return (categories, suppliers);
    }

    private async Task<BulkJobDto> WaitForJobAsync(Uri location)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var job = await ReadAsync<BulkJobDto>(await Admin.GetAsync(location));
            if (job.Status is nameof(BulkJobStatus.Completed) or nameof(BulkJobStatus.Failed))
            {
                return job;
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"El trabajo sigue en estado {job.Status}.");
            }

            await Task.Delay(100);
        }
    }
}
