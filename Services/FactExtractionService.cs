using System.Text.Json;
using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using LanguageBot0._0.Services.Llm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using LlmChatMessage = LanguageBot0._0.Services.Llm.ChatMessage;

namespace LanguageBot0._0.Services;

public interface IFactExtractionService
{
    Task ExtractAndSaveFactsAsync(long chatId, string userMessage, CancellationToken ct = default);

}

public class FactExtractionService : IFactExtractionService
{
    private readonly AppDbContext _dbContext;
    private readonly IDeepSeekClient _deepSeekClient;
    private readonly ILogger<FactExtractionService> _logger;

    public FactExtractionService(
        AppDbContext dbContext,
        IDeepSeekClient deepSeekClient,
        ILogger<FactExtractionService> logger)
    {
        _dbContext = dbContext;
        _deepSeekClient = deepSeekClient;
        _logger = logger;
    }

    public async Task ExtractAndSaveFactsAsync(long chatId, string userMessage, CancellationToken ct = default)
    {
        // Игнорируем пустые сообщения и команды Telegram (/start, /settings и т.д.)
        if (string.IsNullOrWhiteSpace(userMessage) || userMessage.StartsWith("/"))
            return;

        try
        {
            // 1. Формируем системный промпт с предложением разметить категории
            var systemPrompt = """
                Проанализируй сообщение пользователя и извлеки любые НОВЫЕ факты о нем (профессия, увлечения, семья, питомцы, место жительства, уровень языка, цели, предпочтения).

                Для каждого факта укажи наиболее подходящую категорию из списка: "Work", "Hobby", "Schedule", "Goal", "General".

                Отвечай СТРОГО в формате JSON без каких-либо вводных слов или маркдауна:
                {
                  "facts": [
                    { "text": "Работает Python-разработчиком", "category": "Work" },
                    { "text": "Любит кататься на сноуборде", "category": "Hobby" }
                  ]
                }

                Если сообщение НЕ содержит фактов о личности/жизни пользователя, верни:
                {
                  "facts": []
                }
                """;

            // Используем явный LlmChatMessage вместо неоднозначного ChatMessage
            var messages = new List<LlmChatMessage>
            {
                new LlmChatMessage { Role = "system", Content = systemPrompt },
                new LlmChatMessage { Role = "user", Content = userMessage }
            };

            // 2. Запрос к DeepSeek
            var response = await _deepSeekClient.GetCompletionAsync(messages, ct);
            var extractedFacts = ParseFactsResponse(response.Content);

            if (extractedFacts.Count == 0)
                return;

            // 3. Получаем список только АКТИВНЫХ фактов пользователя из БД для защиты от дублей
            var existingFacts = await _dbContext.UserFacts
                .Where(f => f.UserId == chatId && f.IsActive)
                .Select(f => f.FactText.ToLower())
                .ToListAsync(ct);

            var newFactsToAdd = new List<UserFact>();

            foreach (var factDto in extractedFacts)
            {
                var trimmedText = factDto.Text?.Trim();
                if (string.IsNullOrWhiteSpace(trimmedText)) continue;

                // Если такого текста ещё нет среди активных фактов — добавляем
                if (!existingFacts.Contains(trimmedText.ToLower()))
                {
                    newFactsToAdd.Add(new UserFact
                    {
                        UserId = chatId,
                        FactText = trimmedText,
                        Category = string.IsNullOrWhiteSpace(factDto.Category) ? "General" : factDto.Category,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            if (newFactsToAdd.Count > 0)
            {
                await _dbContext.UserFacts.AddRangeAsync(newFactsToAdd, ct);
                await _dbContext.SaveChangesAsync(ct);
                _logger.LogInformation("Извлечено и сохранено {Count} новых фактов для UserId {UserId}", newFactsToAdd.Count, chatId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при автоматическом извлечении фактов для UserId {UserId}", chatId);
        }
    }

    private List<ExtractedFactDto> ParseFactsResponse(string rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse)) return new();

        var text = rawResponse.Trim();

        // Очистка от ```json ... ```
        if (text.StartsWith("```json", StringComparison.OrdinalIgnoreCase)) text = text.Substring(7);
        else if (text.StartsWith("```")) text = text.Substring(3);
        if (text.EndsWith("```")) text = text.Substring(0, text.Length - 3);
        text = text.Trim();

        try
        {
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("facts", out var factsElement) && factsElement.ValueKind == JsonValueKind.Array)
            {
                var result = new List<ExtractedFactDto>();
                foreach (var item in factsElement.EnumerateArray())
                {
                    var textValue = item.TryGetProperty("text", out var t) ? t.GetString() : null;
                    var categoryValue = item.TryGetProperty("category", out var c) ? c.GetString() : "General";

                    if (!string.IsNullOrWhiteSpace(textValue))
                    {
                        result.Add(new ExtractedFactDto { Text = textValue, Category = categoryValue ?? "General" });
                    }
                }
                return result;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось распарсить JSON с фактами. Ответ LLM: {Raw}", rawResponse);
        }

        return new();
    }

    private class ExtractedFactDto
    {
        public string? Text { get; set; }
        public string? Category { get; set; }
    }
}