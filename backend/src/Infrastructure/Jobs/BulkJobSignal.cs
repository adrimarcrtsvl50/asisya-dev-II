using Asisya.Application.Abstractions.Jobs;

namespace Asisya.Infrastructure.Jobs;

/// <summary>Aviso en proceso: varios avisos seguidos equivalen a uno, porque el trabajador vacía la cola al despertar.</summary>
public sealed class BulkJobSignal : IBulkJobSignal, IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Ya hay un aviso pendiente.
        }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        await _semaphore.WaitAsync(timeout, cancellationToken);

    public void Dispose() => _semaphore.Dispose();
}
