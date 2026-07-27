using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services
{
    public interface ITokenUsageTracker
    {
        Task LogUsageAsync(
            long userId,
            string model,
            string requestType,
            int promptTokens,
            int completionTokens,
            long latencyMs,
            bool isSuccess = true,
            string? errorMessage = null);
    }
}
