using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading.Channels;

namespace LanguageBot0._0.Services.Background
{
    public interface IBackgroundTaskQueue
    {
        ValueTask QueueBackgroundWorkItemAsync(Func workItem);
        ValueTask> DequeueAsync(CancellationToken cancellationToken);
    }
}
