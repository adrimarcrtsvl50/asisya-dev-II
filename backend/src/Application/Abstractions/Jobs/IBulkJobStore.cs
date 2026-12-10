using Asisya.Application.Dtos;

namespace Asisya.Application.Abstractions.Jobs;

public interface IBulkJobStore
{
    BulkJobState Create(int quantity, IReadOnlyList<string>? categoryNames = null);

    BulkJobState? Get(Guid id);

    void MarkRunning(Guid id);

    void MarkCompleted(Guid id, int created, long elapsedMilliseconds);

    void MarkFailed(Guid id, string error);
}
