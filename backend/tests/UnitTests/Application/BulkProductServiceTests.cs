using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Asisya.Application.Validation;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.Domain.Exceptions;
using Asisya.UnitTests.Support;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace Asisya.UnitTests.Application;

public sealed class BulkProductServiceTests
{
    private static readonly BulkJobPolicy Policy = new(TimeSpan.FromMinutes(5), MaxAttempts: 3);

    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<ISupplierRepository> _suppliers = new();
    private readonly Mock<IProductBulkWriter> _writer = new();
    private readonly Mock<IBulkJobRepository> _jobs = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IBulkJobSignal> _signal = new();
    private readonly RecordingCache _cache = new();
    private readonly CategorySummary _servers = TestData.Summary("SERVIDORES");
    private readonly CategorySummary _cloud = TestData.Summary("CLOUD");
    private readonly List<Product> _written = [];

    public BulkProductServiceTests()
    {
        _categories.Setup(repository => repository.GetByNamesAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([_cloud, _servers]);
        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _suppliers.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _suppliers.Setup(repository => repository.ListIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([Guid.NewGuid()]);
        _writer.Setup(writer => writer.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Product> products, CancellationToken _) =>
            {
                _written.AddRange(products);
                return _written.Count;
            });
    }

    private BulkProductService Service => new(
        _categories.Object,
        _suppliers.Object,
        _writer.Object,
        _jobs.Object,
        _unitOfWork.Object,
        _signal.Object,
        _cache,
        new GenerateProductsRequestValidator(),
        new CreateProductsBatchRequestValidator(),
        Policy,
        new FakeTimeProvider(new DateTimeOffset(TestData.Now)),
        NullLogger<BulkProductService>.Instance);

    [Fact]
    public async Task Sync_generation_writes_the_products_in_one_call_and_splits_them_between_categories()
    {
        var result = await Service.GenerateAsync(new GenerateProductsRequestDto { Count = 40 }, "admin", CancellationToken.None);

        result.Status.Should().Be(BulkStatuses.Completed);
        result.RequestedCount.Should().Be(40);
        result.InsertedCount.Should().Be(40);
        result.Strategy.Should().Be(CatalogRules.CopyStrategy);
        result.JobId.Should().BeNull();
        _written.Count(product => product.CategoryId == _servers.Id).Should().Be(20);
        _written.Count(product => product.CategoryId == _cloud.Id).Should().Be(20);
        _writer.Verify(writer => writer.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()), Times.Once);
        _cache.Invalidations.Should().Equal(CacheRegions.Products);
    }

    [Fact]
    public async Task Sync_generation_honors_the_requested_categories()
    {
        _categories.Setup(repository => repository.GetByNamesAsync(
                It.Is<IReadOnlyCollection<string>>(names => names.Count == 1 && names.Contains("cloud")), It.IsAny<CancellationToken>()))
            .ReturnsAsync([_cloud]);

        await Service.GenerateAsync(new GenerateProductsRequestDto { Count = 6, Categories = [" cloud ", "CLOUD"] }, "admin", CancellationToken.None);

        _written.Should().HaveCount(6).And.OnlyContain(product => product.CategoryId == _cloud.Id);
    }

    [Fact]
    public async Task Generation_requires_the_categories_to_exist()
    {
        _categories.Setup(repository => repository.GetByNamesAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([_cloud]);

        var act = () => Service.GenerateAsync(new GenerateProductsRequestDto { Count = 4 }, "admin", CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Crea primero las categorías SERVIDORES con POST /Category.");
        _writer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Generation_requires_at_least_one_supplier()
    {
        _suppliers.Setup(repository => repository.ListIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var act = () => Service.GenerateAsync(new GenerateProductsRequestDto { Count = 4 }, "admin", CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>().WithMessage("No hay proveedores registrados para asociar los productos.");
    }

    [Fact]
    public async Task Generation_rejects_an_invalid_request()
    {
        var act = () => Service.GenerateAsync(new GenerateProductsRequestDto { Count = 0, Mode = "x" }, "admin", CancellationToken.None);

        (await act.Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKeys("count", "mode");
    }

    [Fact]
    public async Task Async_generation_stores_a_job_and_wakes_the_worker_without_inserting()
    {
        BulkJob? queued = null;
        _jobs.Setup(repository => repository.AddAsync(It.IsAny<BulkJob>(), It.IsAny<CancellationToken>()))
            .Callback<BulkJob, CancellationToken>((job, _) => queued = job)
            .Returns(Task.CompletedTask);

        var result = await Service.GenerateAsync(
            new GenerateProductsRequestDto { Count = 12, Mode = "ASYNC", Categories = ["SERVIDORES", "CLOUD"] }, "servicio", CancellationToken.None);

        result.Status.Should().Be(BulkStatuses.Queued);
        result.JobId.Should().Be(queued!.Id);
        result.InsertedCount.Should().Be(0);
        queued.RequestedCount.Should().Be(12);
        queued.RequestedBy.Should().Be("servicio");
        queued.Status.Should().Be(BulkJobStatus.Queued);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _signal.Verify(signal => signal.Notify(), Times.Once);
        _writer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Batch_inserts_the_given_products()
    {
        var request = new CreateProductsBatchRequestDto { Items = [TestData.CreateRequest(), TestData.CreateRequest()] };

        var result = await Service.CreateBatchAsync(request, CancellationToken.None);

        result.Status.Should().Be(BulkStatuses.Completed);
        result.RequestedCount.Should().Be(2);
        result.InsertedCount.Should().Be(2);
        _written.Should().HaveCount(2).And.OnlyContain(product => product.ProductName == "Rack de borde");
        _cache.Invalidations.Should().Equal(CacheRegions.Products);
    }

    [Fact]
    public async Task Batch_rejects_unknown_references_and_invalid_items()
    {
        var request = new CreateProductsBatchRequestDto { Items = [TestData.CreateRequest()] };

        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        (await FluentActions.Invoking(() => Service.CreateBatchAsync(request, CancellationToken.None))
            .Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("items.categoryId");

        _categories.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _suppliers.Setup(repository => repository.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        (await FluentActions.Invoking(() => Service.CreateBatchAsync(request, CancellationToken.None))
            .Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("items.supplierId");

        (await FluentActions.Invoking(() => Service.CreateBatchAsync(new CreateProductsBatchRequestDto(), CancellationToken.None))
            .Should().ThrowAsync<ValidationFailedException>()).Which.Errors.Should().ContainKey("items");
        _writer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetJob_returns_the_job_or_fails_when_it_is_missing()
    {
        var job = BulkJob.Queue(Guid.NewGuid(), 10, null, "admin", TestData.Now);
        _jobs.Setup(repository => repository.FindAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        (await Service.GetJobAsync(job.Id, CancellationToken.None)).Id.Should().Be(job.Id);
        await FluentActions.Invoking(() => Service.GetJobAsync(Guid.NewGuid(), CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>().WithMessage("El trabajo de carga no existe.");
    }

    [Fact]
    public async Task Processing_reports_that_the_queue_is_empty()
    {
        (await Service.ProcessNextAsync(CancellationToken.None)).Should().BeFalse();
        _writer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Processing_writes_the_job_and_invalidates_the_cache_when_it_completes()
    {
        var job = ClaimedJob(attempts: 1);
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, job.LeaseToken!.Value, It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid _, IEnumerable<Product> products, CancellationToken _) => new BulkJobWriteResult(true, products.Count(), 12));

        (await Service.ProcessNextAsync(CancellationToken.None)).Should().BeTrue();

        _cache.Invalidations.Should().Equal(CacheRegions.Products);
        _writer.Verify(writer => writer.RefreshStatisticsAsync(20, It.IsAny<CancellationToken>()), Times.Once);
        _jobs.Verify(repository => repository.MarkCompletedAsync(job.Id, CancellationToken.None), Times.Once);
        _jobs.Verify(repository => repository.MarkFailedAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task A_job_is_reported_as_completed_only_after_the_cache_no_longer_serves_old_pages()
    {
        var job = ClaimedJob(attempts: 1);
        var steps = new List<string>();
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BulkJobWriteResult(true, 20, 12));
        _writer.Setup(writer => writer.RefreshStatisticsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback(() => steps.Add($"mantenimiento con {_cache.Invalidations.Count} invalidaciones"))
            .Returns(Task.CompletedTask);
        _jobs.Setup(repository => repository.MarkCompletedAsync(job.Id, It.IsAny<CancellationToken>()))
            .Callback(() => steps.Add($"completado con {_cache.Invalidations.Count} invalidaciones"))
            .ReturnsAsync(true);

        await Service.ProcessNextAsync(CancellationToken.None);

        steps.Should().Equal("mantenimiento con 1 invalidaciones", "completado con 1 invalidaciones");
    }

    [Fact]
    public async Task A_job_whose_rows_were_already_stored_is_closed_without_loading_it_again()
    {
        var job = ClaimedJob(attempts: 1);
        SetProperty(job, nameof(BulkJob.Status), BulkJobStatus.Loaded);
        SetProperty(job, nameof(BulkJob.InsertedCount), 20);

        (await Service.ProcessNextAsync(CancellationToken.None)).Should().BeTrue();

        _writer.Verify(
            writer => writer.WriteForJobAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _cache.Invalidations.Should().Equal(CacheRegions.Products);
        _writer.Verify(writer => writer.RefreshStatisticsAsync(20, It.IsAny<CancellationToken>()), Times.Once);
        _jobs.Verify(repository => repository.MarkCompletedAsync(job.Id, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task A_stored_job_is_still_closed_when_the_instance_is_shutting_down()
    {
        var job = ClaimedJob(attempts: 1);
        using var shutdown = new CancellationTokenSource();
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await shutdown.CancelAsync();
                return new BulkJobWriteResult(true, 20, 12);
            });

        (await Service.ProcessNextAsync(shutdown.Token)).Should().BeTrue();

        _cache.Invalidations.Should().Equal(CacheRegions.Products);
        _jobs.Verify(repository => repository.MarkCompletedAsync(job.Id, CancellationToken.None), Times.Once);
        _jobs.Verify(repository => repository.ReleaseAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Processing_does_not_touch_the_cache_when_another_instance_took_the_job()
    {
        var job = ClaimedJob(attempts: 1);
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BulkJobWriteResult(false, 0, 5));

        (await Service.ProcessNextAsync(CancellationToken.None)).Should().BeTrue();

        _cache.Invalidations.Should().BeEmpty();
        _jobs.Verify(repository => repository.MarkCompletedAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Processing_fails_the_job_at_once_on_a_business_error()
    {
        var job = ClaimedJob(attempts: 1);
        _suppliers.Setup(repository => repository.ListIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        (await Service.ProcessNextAsync(CancellationToken.None)).Should().BeTrue();

        _jobs.Verify(repository => repository.MarkFailedAsync(
            job.Id, job.LeaseToken!.Value, "No hay proveedores registrados para asociar los productos.", CancellationToken.None), Times.Once);
        _jobs.Verify(repository => repository.ReleaseAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Processing_returns_the_job_to_the_queue_after_an_unexpected_error()
    {
        var job = ClaimedJob(attempts: 1);
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("conexión perdida"));

        (await Service.ProcessNextAsync(CancellationToken.None)).Should().BeTrue();

        _jobs.Verify(repository => repository.ReleaseAsync(job.Id, job.LeaseToken!.Value, false, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Processing_gives_up_after_the_last_attempt()
    {
        var job = ClaimedJob(attempts: Policy.MaxAttempts);
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException(new string('e', BulkJob.ErrorMaxLength + 50)));

        await Service.ProcessNextAsync(CancellationToken.None);

        _jobs.Verify(repository => repository.MarkFailedAsync(
            job.Id, job.LeaseToken!.Value, It.Is<string>(reason => reason.Length == BulkJob.ErrorMaxLength), CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Processing_releases_the_job_without_spending_the_attempt_when_the_instance_shuts_down()
    {
        var job = ClaimedJob(attempts: 1);
        using var shutdown = new CancellationTokenSource();
        _writer.Setup(writer => writer.WriteForJobAsync(job.Id, It.IsAny<Guid>(), It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await shutdown.CancelAsync();
                throw new OperationCanceledException(shutdown.Token);
            });

        var act = () => Service.ProcessNextAsync(shutdown.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _jobs.Verify(repository => repository.ReleaseAsync(job.Id, job.LeaseToken!.Value, true, CancellationToken.None), Times.Once);
    }

    /// <summary>Simula un trabajo ya tomado de la cola, con su titular y su número de intento.</summary>
    private BulkJob ClaimedJob(int attempts)
    {
        var job = BulkJob.Queue(Guid.NewGuid(), 20, null, "admin", TestData.Now);
        SetProperty(job, nameof(BulkJob.LeaseToken), (Guid?)Guid.NewGuid());
        SetProperty(job, nameof(BulkJob.Attempts), attempts);
        SetProperty(job, nameof(BulkJob.Status), BulkJobStatus.Running);
        _jobs.Setup(repository => repository.TryClaimNextAsync(Policy.Lease, Policy.MaxAttempts, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        return job;
    }

    private static void SetProperty<T>(BulkJob job, string name, T value) =>
        typeof(BulkJob).GetProperty(name)!.SetValue(job, value);
}
