using DotNetEnv;
using LanguageBot0._0.Data;
using LanguageBot0._0.Services;
using LanguageBot0._0.Services.Background;
using LanguageBot0._0.Services.Llm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
        // --- 1. База данных EF Core ---
        var connectionString = context.Configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=languagebot_db;Username=bot_user;Password=bot_password123";

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        // --- 2. Фоновые очереди задач ---
        services.AddSingleton<IBackgroundTaskQueue>(new BackgroundTaskQueue(capacity: 100));
        services.AddHostedService<QueuedHostedService>();

        // --- 3. Telegram клиент ---
        services.AddSingleton<ITelegramBotClient>(new TelegramBotClient(token));

        // --- 4. Сервисы приложения ---
        // Важно: Сервисы, работающие с DbContext, должны быть Scoped, а не Singleton!
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IConversationService, ConversationService>();
        services.AddScoped<IPromptBuilder, PromptBuilder>();
        services.AddTransient<UpdateHandler>();
        services.AddScoped<IFactExtractionService, FactExtractionService>();

        // --- 5. Фоновая суммаризация истории ---
        services.AddScoped<ISummarizerService, SummarizerService>();
        services.AddSingleton<ISummarizationQueue, SummarizationQueue>();
        services.AddHostedService<SummarizationBackgroundService>();

        // --- 6. LLM Клиент DeepSeek ---
        services.Configure<DeepSeekOptions>(options =>
        {
            options.ApiKey = Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY") ?? string.Empty;
            options.BaseUrl = "https://api.deepseek.com";
            options.Model = "deepseek-chat";
        });

        services.AddHttpClient<IDeepSeekClient, DeepSeekClient>();

        // --- 7. Фоновый сервис бота ---
        services.AddHostedService<BotBackgroundService>();
    })
    .Build();

using (var scope = host.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // Команда EnsureCreated() проверяет, есть ли таблицы в базе.
    // Если таблиц нет (как у нас сейчас), она автоматически создаст их
    // на основе твоих файлов User.cs, UserSettings.cs и других!
    dbContext.Database.EnsureCreated();
}

Console.WriteLine("Запуск бота...");
await host.RunAsync();