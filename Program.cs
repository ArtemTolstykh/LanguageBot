using DotNetEnv;
using LanguageBot0._0.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

// 1. Загрузка переменных окружения из .env
Env.Load();

var token = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN");
if (string.IsNullOrWhiteSpace(token))
{
    Console.WriteLine("ОШИБКА: Токен Telegram бота не найден в файле .env!");
    return;
}

// 2. Сборка Generic Host
var host = Host.CreateDefaultBuilder(args)
    .ConfigureLogging(logging =>
    {
        logging.ClearProviders();
        logging.AddConsole();
        logging.SetMinimumLevel(LogLevel.Information);
    })
    .ConfigureServices((context, services) =>
    {
        // Регистрация клиентов и сервисов
        services.AddSingleton<ITelegramBotClient>(new TelegramBotClient(token));
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<IPromptBuilder, PromptBuilder>();
        services.AddTransient<UpdateHandler>();

        // Регистрация фонового сервиса бота
        services.AddHostedService<BotBackgroundService>();
    })
    .Build();

Console.WriteLine("Запуск бота...");
await host.RunAsync();