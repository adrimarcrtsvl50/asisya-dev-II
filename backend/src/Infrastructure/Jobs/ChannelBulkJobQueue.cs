using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Asisya.Application.Abstractions.Jobs;

namespace Asisya.Infrastructure.Jobs;

public sealed class ChannelBulkJobQueue : IBulkJobQueue, IBulkJobReader
{
    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(new BoundedChannelOptions(64)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true
    });

    public ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken) =>
        _channel.Writer.WriteAsync(jobId, cancellationToken);

    public async IAsyncEnumerable<Guid> ReadAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var jobId in _channel.Reader.ReadAllAsync(cancellationToken))
        {
            yield return jobId;
        }
    }
}
