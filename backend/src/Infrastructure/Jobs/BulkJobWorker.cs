using Asisya.Application.Abstractions.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Asisya.Infrastructure.Jobs;

public sealed class BulkJobWorker : BackgroundService
{
    private readonly IBulkJobReader _reader;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<BulkJobWorker> _logger;

    public BulkJobWorker(IBulkJobReader reader, IServiceScopeFactory scopes, ILogger<BulkJobWorker> logger)
    {
        _reader = reader;
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var jobId in _reader.ReadAllAsync(stoppingToken))
            {
                await ProcessAsync(jobId, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IBulkJobStore>();
        var generator = scope.ServiceProvider.GetRequiredService<IRandomProductGenerator>();
        var job = store.Get(jobId);
        if (job is null)
        {
            return;
        }

        store.MarkRunning(jobId);
        try
        {
            var result = await generator.ExecuteAsync(job.Quantity, job.CategoryNames, cancellationToken);
            store.MarkCompleted(jobId, result.Created, result.ElapsedMilliseconds);
            _logger.LogInformation("Trabajo {JobId} completó {Created} productos.", jobId, result.Created);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "El trabajo {JobId} falló.", jobId);
            store.MarkFailed(jobId, exception.Message);
        }
    }
}
