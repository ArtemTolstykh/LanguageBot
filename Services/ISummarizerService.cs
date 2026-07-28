using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services;

public interface ISummarizerService
{
    Task SummarizeUserHistoryIfNeededAsync(long userId, CancellationToken ct = default);
}
