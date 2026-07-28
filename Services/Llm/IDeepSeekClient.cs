using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services.Llm
{
    public interface IDeepSeekClient
    {
        Task<string> GetCompletionAsync(string prompt, CancellationToken ct = default);
        Task<string> GetCompletionAsync(IEnumerable<ChatMessage> messages, CancellationToken ct = default);
    }
}
