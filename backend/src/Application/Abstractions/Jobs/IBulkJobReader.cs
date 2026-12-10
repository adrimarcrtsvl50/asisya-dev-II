namespace Asisya.Application.Abstractions.Jobs;

public interface IBulkJobReader
{
    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken);
}
