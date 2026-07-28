using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanguageBot0._0.Services.Background;

public class SummarizationBackgroundService : BackgroundService
{
    private readonly ISummarizationQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SummarizationBackgroundService> _logger;

    public SummarizationBackgroundService(
        ISummarizationQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<SummarizationBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Summarization Background Worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                long userId = await _queue.DequeueAsync(stoppingToken);

                // Создаем Scope, так как AppDbContext имеет Scoped lifetime
                using var scope = _scopeFactory.CreateScope();
                var summarizer = scope.ServiceProvider.GetRequiredService<ISummarizerService>();

                await summarizer.SummarizeUserHistoryIfNeededAsync(userId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; // Корректное завершение при остановке приложения
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing summarization from queue.");
            }
        }
    }
}