using Asisya.Application.Abstractions.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Asisya.Infrastructure.Jobs;

/// <summary>
/// Procesa los trabajos de carga pendientes. Cada réplica corre uno: la base reparte el trabajo
/// (<c>FOR UPDATE SKIP LOCKED</c>), así que no se pisan entre ellas.
/// </summary>
public sealed class BulkJobWorker(
    IServiceScopeFactory scopes,
    IBulkJobSignal signal,
    IOptions<BulkJobOptions> options,
    ILogger<BulkJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled)
        {
            logger.LogInformation("El trabajador de cargas está desactivado en esta instancia.");
            return;
        }

        var pollInterval = TimeSpan.FromSeconds(Math.Max(0.1, options.Value.PollIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = false;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<IBulkJobProcessor>();
                processed = await processor.ProcessNextAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Una excepción sin atrapar detendría el host entero: se registra y se sigue sondeando.
                logger.LogError(exception, "Error al procesar la cola de cargas.");
            }

            if (processed)
            {
                continue;
            }

            try
            {
                await signal.WaitAsync(pollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
