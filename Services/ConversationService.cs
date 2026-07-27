using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using LanguageBot0._0.Models.DTOs;
using LanguageBot0._0.Services;
using LanguageBot0._0.Services.Llm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

public class ConversationService : IConversationService
{
    private readonly AppDbContext _db;
    private readonly IDeepSeekClient _llmClient; // Или Ваш ILlmClient
    private readonly ILogger<ConversationService> _logger;

    // Константы конфигурации окна
    private const int SlidingWindowSize = 6;      // Сколько последних сообщений передаем "как есть"
    private const int UnsummarizedThreshold = 12; // Порог несжатых сообщений для запуска суммаризации

    public ConversationService(
        AppDbContext db,
        IDeepSeekClient llmClient,
        ILogger<ConversationService> logger)
    {
        _db = db;
        _llmClient = llmClient;
        _logger = logger;
    }

    /// <summary>
    /// Сохранение нового сообщения в БД
    /// </summary>
    public async Task SaveMessageAsync(long userId, string role, string content, CancellationToken ct = default)
    {
        var message = new ChatMessage
        {
            UserId = userId,
            Role = role, // "user" или "assistant"
            Content = content,
            CreatedAt = DateTime.UtcNow,
            IsSummarized = false
        };

        _db.ChatMessages.Add(message);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Сборка контекста для отправки в LLM: [Сжатое прошлое] + [6 последних сообщений]
    /// </summary>
    public async Task<List<ChatMessageDto>> GetContextMessagesAsync(long userId, CancellationToken ct = default)
    {
        var result = new List<ChatMessageDto>();

        // 1. Достаем имеющуюся саммари (если есть)
        var summary = await _db.ConversationSummaries
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        if (summary != null && !string.IsNullOrWhiteSpace(summary.SummaryText))
        {
            result.Add(new ChatMessageDto(
                "system",
                $"[PREVIOUS CONVERSATION SUMMARY]: {summary.SummaryText}"
            ));
        }

        // 2. Достаем последние N сообщений скользящего окна
        var recentMessages = await _db.ChatMessages
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(SlidingWindowSize)
            .OrderBy(m => m.CreatedAt) // Возвращаем хронологический порядок
            .ToListAsync(ct);

        result.AddRange(recentMessages.Select(m => new ChatMessageDto(m.Role, m.Content)));

        return result;
    }

    /// <summary>
    /// Проверка и фоновое сжатие старых сообщений
    /// </summary>
    public async Task CheckAndSummarizeIfNeededAsync(long userId, CancellationToken ct = default)
    {
        // Считаем количество несжатых сообщений
        var unsummarizedCount = await _db.ChatMessages
            .Where(m => m.UserId == userId && !m.IsSummarized)
            .CountAsync(ct);

        if (unsummarizedCount < UnsummarizedThreshold)
        {
            return; // Рано сжимать
        }

        _logger.LogInformation("Starting conversation summarization for UserId {UserId}. Unsummarized messages: {Count}", userId, unsummarizedCount);

        // Берем ВСЕ несжатые сообщения, КРОМЕ последних N (которые входят в текущее скользящее окно)
        var messagesToSummarize = await _db.ChatMessages
            .Where(m => m.UserId == userId && !m.IsSummarized)
            .OrderByDescending(m => m.CreatedAt)
            .Skip(SlidingWindowSize) // Оставляем свежее окно нетронутым
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(ct);

        if (!messagesToSummarize.Any())
            return;

        // Запрашиваем существующий пересказ
        var existingSummary = await _db.ConversationSummaries
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        string oldSummaryText = existingSummary?.SummaryText ?? "No prior summary.";

        // Формируем текст сообщений для сжатия
        var formattedDialogue = string.Join("\n", messagesToSummarize.Select(m => $"{m.Role.ToUpper()}: {m.Content}"));

        var prompt = $"""
            You are a conversation summarizer for a language learning app.
            Update the existing summary by integrating the new dialogue segment.

            EXISTING SUMMARY:
            {oldSummaryText}

            NEW DIALOGUE SEGMENT:
            {formattedDialogue}

            INSTRUCTIONS:
            - Keep the summary in English.
            - Focus on key topics discussed, personal preferences mentioned by the user, and major language struggles.
            - Keep it concise (max 3-4 bullet points or short sentences).
            """;

        // Вызываем LLM для генерации нового саммари
        string newSummaryText = await _llmClient.GenerateTextAsync(prompt, ct);

        // Обновляем или создаем запись саммари
        if (existingSummary == null)
        {
            existingSummary = new ConversationSummary
            {
                UserId = userId,
                SummaryText = newSummaryText,
                UpdatedAt = DateTime.UtcNow
            };
            _db.ConversationSummaries.Add(existingSummary);
        }
        else
        {
            existingSummary.SummaryText = newSummaryText;
            existingSummary.UpdatedAt = DateTime.UtcNow;
        }

        // Помечаем обработанные сообщения как сжатые
        foreach (var msg in messagesToSummarize)
        {
            msg.IsSummarized = true;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Summarization completed successfully for UserId {UserId}.", userId);
    }
}