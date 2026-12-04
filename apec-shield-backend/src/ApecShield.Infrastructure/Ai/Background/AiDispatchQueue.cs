using System.Threading.Channels;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// In-process hand-off of job ids to <see cref="AiDispatchService"/>, so AI calls never run inside an HTTP request.
/// The database is the source of truth: an id dropped here (queue full, process restart) is found again by the
/// maintenance sweep, which re-queues every due <c>Queued</c> job.
/// </summary>
internal sealed class AiDispatchQueue
{
    private const int Capacity = 1000;

    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(new BoundedChannelOptions(Capacity)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = true,
        SingleWriter = false,
    });

    public ChannelReader<Guid> Reader => _channel.Reader;

    public void Enqueue(Guid jobId) => _channel.Writer.TryWrite(jobId);
}
