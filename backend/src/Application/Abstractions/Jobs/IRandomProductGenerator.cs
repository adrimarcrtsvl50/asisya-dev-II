using Asisya.Application.Catalog;

namespace Asisya.Application.Abstractions.Jobs;

public interface IRandomProductGenerator
{
    Task<BulkExecutionResult> ExecuteAsync(int quantity, IReadOnlyList<string>? categoryNames, CancellationToken cancellationToken);
}
