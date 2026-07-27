using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services.Background
{
    public class BackgroundTaskQueue : IBackgroundTaskQueue
    {
        private readonly Channel> _queue;

    public BackgroundTaskQueue(int capacity = 100)
        {
            // BoundedChannel защищает оперативку: если в очереди уже 100 задач,
            // новые вызовы будут мягко ждать освобождения места.
            var options = new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true // У нас 1 воркер читает из очереди
            };
            _queue = Channel.CreateBounded > (options);
        }

        public async ValueTask QueueBackgroundWorkItemAsync(Func workItem)
        {
            ArgumentNullException.ThrowIfNull(workItem);
            await _queue.Writer.WriteAsync(workItem);
        }

        public async ValueTask> DequeueAsync(CancellationToken cancellationToken)
        {
            return await _queue.Reader.ReadAsync(cancellationToken);
        }
    }
}
