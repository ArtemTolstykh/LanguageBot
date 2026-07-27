using LanguageBot0._0.Models;
using LanguageBot0._0.Services;
using LanguageBot0._0.Services.Background; // 👈 Добавлено
using Microsoft.Extensions.DependencyInjection; // 👈 Добавлено
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace LanguageBot0._0.Services;

public class UpdateHandler
{
    private readonly ITelegramBotClient _botClient;
    private readonly IUserService _userService;
    private readonly IPromptBuilder _promptBuilder;
    private readonly IConversationService _conversationService; // 👈 1. Сервис диалогов
    private readonly IBackgroundTaskQueue _taskQueue;          // 👈 2. Фоновая очередь
    private readonly ILogger<UpdateHandler> _logger;

    public UpdateHandler(
        ITelegramBotClient botClient,
        IUserService userService,
        IPromptBuilder promptBuilder,
        IConversationService conversationService, // 👈 Внедряем
        IBackgroundTaskQueue taskQueue,           // 👈 Внедряем
        ILogger<UpdateHandler> logger)
    {
        _botClient = botClient;
        _userService = userService;
        _promptBuilder = promptBuilder;
        _conversationService = conversationService;
        _taskQueue = taskQueue;
        _logger = logger;
    }

    public async Task HandleUpdateAsync(Update update, CancellationToken cancellationToken)
    {
        try
        {
            if (update.Type == UpdateType.Message && update.Message is { } message)
            {
                await HandleMessageAsync(message, cancellationToken);
            }
            else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery is { } callbackQuery)
            {
                await HandleCallbackQueryAsync(callbackQuery, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обработке обновления {UpdateId}", update.Id);
        }
    }

    private async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;
        var text = message.Text ?? string.Empty;
        var userSettings = _userService.GetOrCreateSettings(chatId);

        // 1. Системная команда /start
        if (text == "/start")
        {
            _userService.ResetOnboarding(chatId);
            await SendWelcomeCardAsync(chatId, message.From?.LanguageCode, cancellationToken);
            return;
        }

        if (text == "⚙️ Настройки" || text == "/settings")
        {
            await SendSettingsMenuAsync(chatId, userSettings, cancellationToken);
            return;
        }

        if (text == "💬 Чат с AI")
        {
            if (userSettings.CurrentStep != OnboardingStep.Completed)
            {
                await SafeDeleteMessageAsync(chatId, message.MessageId, cancellationToken);
                await SendWelcomeCardAsync(chatId, message.From?.LanguageCode, cancellationToken);
                return;
            }

            await _botClient.SendMessage(chatId, "💬 Вы в режиме общения! Напишите мне сообщение на английском.", cancellationToken: cancellationToken);
            return;
        }

        // 2. Обработка текстовых вводов во время мастера настройки
        if (userSettings.CurrentStep == OnboardingStep.AwaitingNativeLangText)
        {
            await SafeDeleteMessageAsync(chatId, message.MessageId, cancellationToken);
            userSettings.NativeLanguage = SanitizeInput(text);
            await AskLearningLanguageAsync(chatId, userSettings.OnboardingMessageId, cancellationToken);
            return;
        }

        if (userSettings.CurrentStep == OnboardingStep.AwaitingGoalText)
        {
            await SafeDeleteMessageAsync(chatId, message.MessageId, cancellationToken);
            userSettings.Goal = SanitizeInput(text);
            await FinishOnboardingAsync(chatId, userSettings, cancellationToken);
            return;
        }

        // 3. Блокировка: Если профиль НЕ настроен — удаляем лишние сообщения
        if (userSettings.CurrentStep != OnboardingStep.Completed)
        {
            await SafeDeleteMessageAsync(chatId, message.MessageId, cancellationToken);
            await SendWelcomeCardAsync(chatId, message.From?.LanguageCode, cancellationToken);
            return;
        }

        // ================================================================
        // 4. РЕЖИМ АКТИВНОГО ЧАТА С AI (ОБНОВЛЕННЫЙ БЛОК)
        // ================================================================

        // 4.1. Сохраняем входящее сообщение пользователя в базу
        await _conversationService.SaveMessageAsync(chatId, "user", text, cancellationToken);

        // 4.2. Получаем историю диалога для контекста
        var contextHistory = await _conversationService.GetContextMessagesAsync(chatId, cancellationToken);

        // 4.3. Собираем системный промпт (добавлен await и вызов Async-версии)
        var masterPrompt = await _promptBuilder.BuildMasterPromptAsync(chatId, userSettings, cancellationToken);

        // (Здесь в будущем будет вызов real DeepSeek client)
        var mockJsonResponse = $"""
            *🇬🇧 Ответ на английском:*
            Hello! That's a great topic to discuss. What do you think about it?

            ---
            *📝 Разбор и исправления ({EscapeMarkdown(userSettings.NativeLanguage)}):*
            Ваше сообщение: "{EscapeMarkdown(text)}"
            Ошибок не обнаружено! Отличная грамматика.
            """;

        var responseMessage = $"💡 *[MOCK AI RESPONSE]*\n\n{mockJsonResponse}\n\n" +
                              $"⚙️ _Использован Master Prompt_\n```json\n{masterPrompt}\n```";

        // 4.4. Сохраняем ответ бота в базу
        await _conversationService.SaveMessageAsync(chatId, "assistant", responseMessage, cancellationToken);

        // 4.5. Отправляем ответ пользователю в Telegram
        await _botClient.SendMessage(chatId, responseMessage, parseMode: ParseMode.Markdown, cancellationToken: cancellationToken);

        // ----------------------------------------------------------------
        // 4.6. ОТПРАВЛЯЕМ АНАЛИТИКУ В ФОНОВУЮ ОЧЕРЕДЬ (После ответа пользователю)
        // ----------------------------------------------------------------

        // Задача 1: Проверка и сжатие контекста
        await _taskQueue.QueueBackgroundWorkItemAsync(async (serviceProvider, ct) =>
        {
            var conversationService = serviceProvider.GetRequiredService<IConversationService>();
            await conversationService.CheckAndSummarizeIfNeededAsync(chatId, ct);
        });

        // Задача 2: Автоматическое извлечение фактов о пользователе
        await _taskQueue.QueueBackgroundWorkItemAsync(async (serviceProvider, ct) =>
        {
            var factService = serviceProvider.GetRequiredService<IFactExtractionService>();
            await factService.ExtractAndSaveFactsAsync(chatId, text, ct);
        });
    }

    private async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        var chatId = callbackQuery.Message!.Chat.Id;
        var messageId = callbackQuery.Message.MessageId;
        var data = callbackQuery.Data ?? string.Empty;
        var settings = _userService.GetOrCreateSettings(chatId);

        settings.OnboardingMessageId = messageId;

        if (data.EndsWith("_disabled"))
        {
            await _botClient.AnswerCallbackQuery(
                callbackQuery.Id,
                "⚠️ Этот язык пока недоступен. В альфа-версии доступен только English!",
                showAlert: true,
                cancellationToken: cancellationToken);
            return;
        }

        await _botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);

        if (data == "start_onboarding" || data == "restart_onboarding")
        {
            _userService.ResetOnboarding(chatId);
            await StartOnboardingAsync(chatId, messageId, callbackQuery.From.LanguageCode, cancellationToken);
            return;
        }

        if (data.StartsWith("lang_native:"))
        {
            var lang = data.Replace("lang_native:", "");
            if (lang == "other")
            {
                settings.CurrentStep = OnboardingStep.AwaitingNativeLangText;
                await EditOrSendMessageAsync(chatId, messageId, "✍️ Напишите ваш родной язык сообщением в чат:", null, cancellationToken);
            }
            else
            {
                settings.NativeLanguage = lang;
                await AskLearningLanguageAsync(chatId, messageId, cancellationToken);
            }
        }
        else if (data.StartsWith("lang_learn:"))
        {
            settings.LearningLanguage = data.Replace("lang_learn:", "");
            await AskLevelAsync(chatId, messageId, cancellationToken);
        }
        else if (data.StartsWith("set_level:"))
        {
            settings.Level = data.Replace("set_level:", "");
            await AskGoalAsync(chatId, messageId, cancellationToken);
        }
        else if (data.StartsWith("set_goal:"))
        {
            var goal = data.Replace("set_goal:", "");
            if (goal == "custom")
            {
                settings.CurrentStep = OnboardingStep.AwaitingGoalText;
                await EditOrSendMessageAsync(chatId, messageId, "✍️ Напишите вашу цель обучения сообщением в чат:", null, cancellationToken);
            }
            else
            {
                settings.Goal = goal;
                await FinishOnboardingAsync(chatId, settings, cancellationToken);
            }
        }
    }

    #region UI & Onboarding Flow (Single Message Editing)

    private async Task SendWelcomeCardAsync(long chatId, string? tgLanguageCode, CancellationToken cancellationToken)
    {
        var settings = _userService.GetOrCreateSettings(chatId);

        if (settings.OnboardingMessageId.HasValue)
        {
            await SafeDeleteMessageAsync(chatId, settings.OnboardingMessageId.Value, cancellationToken);
        }

        var welcomeText =
            "👋 *Добро пожаловать в English Tutor Bot!*\n\n" +
            "🤖 *Что умеет этот бот?*\n" +
            "• *AI-собеседник:* Живая речевая практика на интересные вам темы.\n" +
            "• *Разбор ошибок:* Мгновенная проверка грамматики и объяснения на вашем родном языке.\n" +
            "• *Адаптивный уровень:* Бот подстраивает сложность речи под ваш уровень (A1–C2).\n\n" +
            "📌 *Перед началом общения необходимо пройти быструю настройку профиля.*";

        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("🚀 Начать настройку", "start_onboarding") }
        });

        var sentMessage = await _botClient.SendMessage(
            chatId,
            welcomeText,
            parseMode: ParseMode.Markdown,
            replyMarkup: keyboard,
            cancellationToken: cancellationToken);

        settings.OnboardingMessageId = sentMessage.MessageId;
    }

    private async Task StartOnboardingAsync(long chatId, int? messageId, string? tgLanguageCode, CancellationToken cancellationToken)
    {
        var settings = _userService.GetOrCreateSettings(chatId);
        settings.CurrentStep = OnboardingStep.AwaitingNativeLang;

        var detectedLang = DetectLanguageName(tgLanguageCode);
        var keyboard = new List<InlineKeyboardButton[]>();

        if (!string.IsNullOrEmpty(detectedLang))
        {
            keyboard.Add([InlineKeyboardButton.WithCallbackData($"🌐 Ваш язык в Telegram ({detectedLang})", $"lang_native:{detectedLang}")]);
        }

        keyboard.Add([InlineKeyboardButton.WithCallbackData("🇷🇺 Русский", "lang_native:Русский"), InlineKeyboardButton.WithCallbackData("🇬🇧 English", "lang_native:English")]);
        keyboard.Add([InlineKeyboardButton.WithCallbackData("🇪🇸 Español", "lang_native:Español"), InlineKeyboardButton.WithCallbackData("🇩🇪 Deutsch", "lang_native:Deutsch")]);
        keyboard.Add([InlineKeyboardButton.WithCallbackData("🇫🇷 Français", "lang_native:Français"), InlineKeyboardButton.WithCallbackData("✏️ Другой", "lang_native:other")]);

        var text = "🎯 *Шаг 1 из 4:* Выберите ваш родной язык:";
        await EditOrSendMessageAsync(chatId, messageId, text, new InlineKeyboardMarkup(keyboard), cancellationToken);
    }

    private async Task AskLearningLanguageAsync(long chatId, int? messageId, CancellationToken cancellationToken)
    {
        var settings = _userService.GetOrCreateSettings(chatId);
        settings.CurrentStep = OnboardingStep.AwaitingLearningLang;

        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("🇬🇧 English (Доступно)", "lang_learn:English") },
            new[] { InlineKeyboardButton.WithCallbackData("🇪🇸 Español (Скоро)", "lang_learn:Spanish_disabled"), InlineKeyboardButton.WithCallbackData("🇩🇪 Deutsch (Скоро)", "lang_learn:German_disabled") }
        });

        var text = "🎯 *Шаг 2 из 4:* Выберите язык, который хотите изучать:";
        await EditOrSendMessageAsync(chatId, messageId, text, keyboard, cancellationToken);
    }

    private async Task AskLevelAsync(long chatId, int? messageId, CancellationToken cancellationToken)
    {
        var settings = _userService.GetOrCreateSettings(chatId);
        settings.CurrentStep = OnboardingStep.AwaitingLevel;

        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("A1 (Beginner)", "set_level:A1"), InlineKeyboardButton.WithCallbackData("A2 (Elementary)", "set_level:A2") },
            new[] { InlineKeyboardButton.WithCallbackData("B1 (Intermediate)", "set_level:B1"), InlineKeyboardButton.WithCallbackData("B2 (Upper-Interm.)", "set_level:B2") },
            new[] { InlineKeyboardButton.WithCallbackData("C1 (Advanced)", "set_level:C1"), InlineKeyboardButton.WithCallbackData("C2 (Proficient)", "set_level:C2") }
        });

        var text = "📊 *Шаг 3 из 4:* Укажите ваш текущий уровень владения языком:";
        await EditOrSendMessageAsync(chatId, messageId, text, keyboard, cancellationToken);
    }

    private async Task AskGoalAsync(long chatId, int? messageId, CancellationToken cancellationToken)
    {
        var settings = _userService.GetOrCreateSettings(chatId);
        settings.CurrentStep = OnboardingStep.AwaitingGoal;

        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("🗣 Разговорная речь", "set_goal:Разговорная речь") },
            new[] { InlineKeyboardButton.WithCallbackData("💼 Работа и бизнес", "set_goal:Работа и бизнес") },
            new[] { InlineKeyboardButton.WithCallbackData("✈️ Путешествия", "set_goal:Путешествия") },
            new[] { InlineKeyboardButton.WithCallbackData("✏️ Свой вариант...", "set_goal:custom") }
        });

        var text = "🚀 *Шаг 4 из 4:* Какая ваша главная цель обучения?";
        await EditOrSendMessageAsync(chatId, messageId, text, keyboard, cancellationToken);
    }

    private async Task FinishOnboardingAsync(long chatId, UserSettings settings, CancellationToken cancellationToken)
    {
        settings.CurrentStep = OnboardingStep.Completed;

        if (settings.OnboardingMessageId.HasValue)
        {
            await SafeDeleteMessageAsync(chatId, settings.OnboardingMessageId.Value, cancellationToken);
            settings.OnboardingMessageId = null;
        }

        var mainMenuKeyboard = new ReplyKeyboardMarkup(new[]
        {
            new KeyboardButton[] { "💬 Чат с AI", "⚙️ Настройки" }
        })
        {
            ResizeKeyboard = true
        };

        var summary = $"🎉 *Настройка успешно завершена!*\n\n" +
                      $"• *Родной язык:* {EscapeMarkdown(settings.NativeLanguage)}\n" +
                      $"• *Изучаемый язык:* {EscapeMarkdown(settings.LearningLanguage)}\n" +
                      $"• *Уровень:* {EscapeMarkdown(settings.Level)}\n" +
                      $"• *Цель:* {EscapeMarkdown(settings.Goal)}\n\n" +
                      $"Мастер-промт сформирован. Чат очищен — можете начинать разговор!";

        await _botClient.SendMessage(chatId, summary, parseMode: ParseMode.Markdown, replyMarkup: mainMenuKeyboard, cancellationToken: cancellationToken);
    }

    private async Task SendSettingsMenuAsync(long chatId, UserSettings settings, CancellationToken cancellationToken)
    {
        var text = $"⚙️ *Текущие настройки профиля:*\n\n" +
                   $"• *Родной язык:* {EscapeMarkdown(settings.NativeLanguage)}\n" +
                   $"• *Изучаемый язык:* {EscapeMarkdown(settings.LearningLanguage)}\n" +
                   $"• *Уровень:* {EscapeMarkdown(settings.Level)}\n" +
                   $"• *Цель:* {EscapeMarkdown(settings.Goal)}";

        var keyboard = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("🔄 Пройти настройку заново", "restart_onboarding") }
        });

        var sentMessage = await _botClient.SendMessage(chatId, text, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: cancellationToken);
        settings.OnboardingMessageId = sentMessage.MessageId;
    }

    #endregion

    #region Helper Methods (Editing & Cleanup)

    private async Task EditOrSendMessageAsync(long chatId, int? messageId, string text, InlineKeyboardMarkup? keyboard, CancellationToken ct)
    {
        if (messageId.HasValue)
        {
            try
            {
                await _botClient.EditMessageText(
                    chatId: chatId,
                    messageId: messageId.Value,
                    text: text,
                    parseMode: ParseMode.Markdown,
                    replyMarkup: keyboard,
                    cancellationToken: ct);
                return;
            }
            catch (ApiRequestException ex) when (ex.Message.Contains("message is not modified"))
            {
                return;
            }
            catch
            {
                // Если редактирование не удалось, отправляем новое
            }
        }

        var sent = await _botClient.SendMessage(chatId, text, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        var settings = _userService.GetOrCreateSettings(chatId);
        settings.OnboardingMessageId = sent.MessageId;
    }

    private async Task SafeDeleteMessageAsync(long chatId, int messageId, CancellationToken ct)
    {
        try
        {
            await _botClient.DeleteMessage(chatId, messageId, cancellationToken: ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось удалить сообщение {MessageId} в чате {ChatId}", messageId, chatId);
        }
    }

    private static string? DetectLanguageName(string? code)
    {
        return code?.ToLower() switch
        {
            "ru" => "Русский",
            "en" => "English",
            "es" => "Español",
            "de" => "Deutsch",
            "fr" => "Français",
            "uk" => "Українська",
            "kk" => "Қазақша",
            _ => null
        };
    }

    private static string EscapeMarkdown(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text
            .Replace("_", "\\_")
            .Replace("*", "\\*")
            .Replace("`", "\\`")
            .Replace("[", "\\[");
    }

    private static string SanitizeInput(string text)
    {
        return text.Trim();
    }

    #endregion
}