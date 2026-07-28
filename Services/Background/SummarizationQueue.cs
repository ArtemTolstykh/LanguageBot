using System.Threading.Channels;

namespace LanguageBot0._0.Services.Background;

public interface ISummarizationQueue
{
    void QueueUserForSummarization(long userId);
    ValueTask<long> DequeueAsync(CancellationToken ct);
}

public class SummarizationQueue : ISummarizationQueue
{
    // Bounded channel предотвращает переполнение памяти при пиковых нагрузках
    private readonly Channel<long> _channel = Channel.CreateBounded<long>(new BoundedChannelOptions(500)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true
    });

    public void QueueUserForSummarization(long userId)
    {
        _channel.Writer.TryWrite(userId);
    }

    public ValueTask<long> DequeueAsync(CancellationToken ct)
    {
        return _channel.Reader.ReadAsync(ct);
    }
}