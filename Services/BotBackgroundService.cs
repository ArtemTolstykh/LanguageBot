using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;

namespace LanguageBot0._0.Services;

public class BotBackgroundService : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly UpdateHandler _updateHandler;
    private readonly ILogger<BotBackgroundService> _logger;

    public BotBackgroundService(
        ITelegramBotClient botClient,
        UpdateHandler updateHandler,
        ILogger<BotBackgroundService> logger)
    {
        _botClient = botClient;
        _updateHandler = updateHandler;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery],
            DropPendingUpdates = true // Пропускаем старые сообщения при старте
        };

        _logger.LogInformation("Запуск Telegram Bot Polling...");

        _botClient.StartReceiving(
            updateHandler: async (bot, update, ct) => await _updateHandler.HandleUpdateAsync(update, ct),
            errorHandler: (bot, exception, ct) =>
            {
                _logger.LogError(exception, "Ошибка при работе Telegram Polling");
                return Task.CompletedTask;
            },
            receiverOptions: receiverOptions,
            cancellationToken: stoppingToken
        );

        await Task.Delay(-1, stoppingToken);
    }
}