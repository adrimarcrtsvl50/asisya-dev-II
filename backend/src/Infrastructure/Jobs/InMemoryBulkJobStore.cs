using System.Collections.Concurrent;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Dtos;

namespace Asisya.Infrastructure.Jobs;

public sealed class InMemoryBulkJobStore : IBulkJobStore
{
    private readonly ConcurrentDictionary<Guid, BulkJobState> _jobs = new();

    public BulkJobState Create(int quantity, IReadOnlyList<string>? categoryNames = null)
    {
        var job = new BulkJobState
        {
            Id = Guid.NewGuid(),
            Quantity = quantity,
            CategoryNames = categoryNames?.ToArray() ?? [],
            Status = "Queued",
            CreatedAt = DateTime.UtcNow
        };
        _jobs[job.Id] = job;
        return job;
    }

    public BulkJobState? Get(Guid id) => _jobs.TryGetValue(id, out var job) ? job : null;

    public void MarkRunning(Guid id)
    {
        if (_jobs.TryGetValue(id, out var job))
        {
            job.Status = "Running";
        }
    }

    public void MarkCompleted(Guid id, int created, long elapsedMilliseconds)
    {
        if (_jobs.TryGetValue(id, out var job))
        {
            job.Status = "Completed";
            job.Created = created;
            job.ElapsedMilliseconds = elapsedMilliseconds;
        }
    }

    public void MarkFailed(Guid id, string error)
    {
        if (_jobs.TryGetValue(id, out var job))
        {
            job.Status = "Failed";
            job.Error = error;
        }
    }
}
