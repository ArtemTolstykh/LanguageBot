using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using LanguageBot0._0.Services.Llm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageBot0._0.Services;

public class SummarizerService : ISummarizerService
{
    private readonly AppDbContext _db;
    private readonly IDeepSeekClient _llmClient;
    private readonly ILogger<SummarizerService> _logger;

    private const int SlidingWindowSize = 6;      // Окно свежих сообщений (не сжимаем)
    private const int UnsummarizedThreshold = 12; // Минимальное кол-во сообщений для старта сжатия

    public SummarizerService(
        AppDbContext db,
        IDeepSeekClient llmClient,
        ILogger<SummarizerService> logger)
    {
        _db = db;
        _llmClient = llmClient;
        _logger = logger;
    }

    public async Task SummarizeUserHistoryIfNeededAsync(long userId, CancellationToken ct = default)
    {
        // 1. Быстрая проверка: достаточно ли накопилось несжатых сообщений
        var unsummarizedCount = await _db.ChatMessages
            .Where(m => m.UserId == userId && !m.IsSummarized)
            .CountAsync(ct);

        if (unsummarizedCount < UnsummarizedThreshold)
            return;

        _logger.LogInformation("Starting summarization for UserId {UserId}. Unsummarized count: {Count}",
            userId, unsummarizedCount);

        // 2. Берем все несжатые сообщения, КРОМЕ последних N (они остаются в скользящем окне)
        var messagesToSummarize = await _db.ChatMessages
            .Where(m => m.UserId == userId && !m.IsSummarized)
            .OrderByDescending(m => m.CreatedAt)
            .Skip(SlidingWindowSize)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(ct);

        if (messagesToSummarize.Count == 0)
            return;

        // 3. Получаем существующий пересказ
        var existingSummary = await _db.ConversationSummaries
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        string oldSummaryText = existingSummary?.SummaryText ?? "No prior summary available.";

        // 4. Формируем диалог для генерации
        var formattedDialogue = string.Join("\n",
            messagesToSummarize.Select(m => $"{m.Role.ToUpper()}: {m.Content}"));

        var prompt = $"""
            You are a memory manager for an AI language tutor.
            Update the existing student profile summary by incorporating the new dialogue segment.

            EXISTING SUMMARY:
            {oldSummaryText}

            NEW DIALOGUE SEGMENT:
            {formattedDialogue}

            INSTRUCTIONS:
            - Write in English.
            - Focus on: user's learning goals, topics discussed, personal context mentioned, grammar/vocabulary weaknesses.
            - Omit filler conversation and greetings.
            - Keep it concise (3-5 bullet points max).
            """;

        try
        {
            // 5. Запрос к LLM
            var summaryResponse = await _llmClient.GetCompletionAsync(prompt, ct);
            string newSummaryText = summaryResponse.Content;

            if (string.IsNullOrWhiteSpace(newSummaryText))
            {
                _logger.LogWarning("LLM returned empty summary for UserId {UserId}.", userId);
                return;
            }

            // 6. Обновляем или создаем запись саммари
            if (existingSummary == null)
            {
                _db.ConversationSummaries.Add(new ConversationSummary
                {
                    UserId = userId,
                    SummaryText = newSummaryText.Trim(),
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existingSummary.SummaryText = newSummaryText.Trim();
                existingSummary.UpdatedAt = DateTime.UtcNow;
            }

            // 7. Помечаем обработанные сообщения как сжатые
            foreach (var msg in messagesToSummarize)
            {
                msg.IsSummarized = true;
            }

            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Successfully updated summary for UserId {UserId}.", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate summary for UserId {UserId}", userId);
            // Флаги IsSummarized не взводятся, так что попытка повторится при следующем сообщении
        }
    }
}