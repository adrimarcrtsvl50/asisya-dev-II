namespace Asisya.Application.Abstractions.Jobs;

public interface IBulkJobQueue
{
    ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken);
}
