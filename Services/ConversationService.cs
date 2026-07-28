using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using LanguageBot0._0.Models.DTOs;
using LanguageBot0._0.Services.Background; // Добавлен using для очереди
using LanguageBot0._0.Services.Llm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using ChatMessageEntity = LanguageBot0._0.Entities.ChatMessage;

namespace LanguageBot0._0.Services;

public class ConversationService : IConversationService
{
    private readonly AppDbContext _db;
    private readonly IDeepSeekClient _llmClient;
    private readonly ILogger<ConversationService> _logger;
    private readonly ISummarizationQueue _queue; // Добавляем очередь

    // Константы конфигурации окна
    private const int SlidingWindowSize = 6;

    public ConversationService(
        AppDbContext db,
        IDeepSeekClient llmClient,
        ILogger<ConversationService> logger,
        ISummarizationQueue queue) // Инжектим очередь
    {
        _db = db;
        _llmClient = llmClient;
        _logger = logger;
        _queue = queue;
    }

    /// <summary>
    /// Сохранение нового сообщения в БД и отправка сигнала на фоновую суммаризацию
    /// </summary>
    public async Task SaveMessageAsync(long userId, string role, string content, CancellationToken ct = default)
    {
        var message = new ChatMessageEntity
        {
            UserId = userId,
            Role = role,
            Content = content,
            CreatedAt = DateTime.UtcNow,
            IsSummarized = false
        };

        _db.ChatMessages.Add(message);
        await _db.SaveChangesAsync(ct);

        // Отправляем ID пользователя в фоновую очередь на проверку
        _queue.QueueUserForSummarization(userId);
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
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(ct);

        result.AddRange(recentMessages.Select(m => new ChatMessageDto(m.Role, m.Content)));

        return result;
    }
}