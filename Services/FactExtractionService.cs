using System.Text.Json;
using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using LanguageBot0._0.Models.DTOs;
using LanguageBot0._0.Services.Llm;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageBot0._0.Services;

public interface IFactExtractionService
{
    Task ExtractAndSaveFactsAsync(long userId, string userMessageText, CancellationToken ct = default);
}

public class FactExtractionService : IFactExtractionService
{
    private readonly AppDbContext _db;
    private readonly IDeepSeekClient _llmClient;
    private readonly ILogger<FactExtractionService> _logger;

    public FactExtractionService(
        AppDbContext db,
        IDeepSeekClient llmClient,
        ILogger<FactExtractionService> logger)
    {
        _db = db;
        _llmClient = llmClient;
        _logger = logger;
    }

    public async Task ExtractAndSaveFactsAsync(long userId, string userMessageText, CancellationToken ct = default)
    {
        // 1. Простая эвристика: пропускаем слишком короткие реплики
        if (string.IsNullOrWhiteSpace(userMessageText) || userMessageText.Trim().Length < 12)
        {
            return;
        }

        // 2. Формируем промпт для экстракции фактов
        var prompt = $@"
                Analyze the following user message from a language learning chat.
                Extract ANY long-term personal facts about the user mentioned implicitly or explicitly.

                CATEGORIES TO EXTRACT:
                - Profession/Work/Studies (e.g., ""Works as a Software Engineer"")
                - Hobbies/Interests/Sports (e.g., ""Plays guitar"", ""Loves snowboarding"")
                - Family/Pets/Relationships (e.g., ""Has a dog named Max"", ""Married"")
                - Location/Origin (e.g., ""Lives in Georgia"", ""From Kazakhstan"")
                - Goals/Preferences (e.g., ""Preparing for IELTS"", ""Enjoys sci-fi books"")

                IGNORE temporary states (e.g., ""tired today"", ""going to bed"", ""eating lunch"").

                USER MESSAGE: ""{userMessageText}""

                RETURN ONLY A VALID JSON OBJECT IN THIS EXACT FORMAT:
                {{""facts"": [""Fact 1"", ""Fact 2""]}}
                If no long-term facts are found, return: {{""facts"": []}}
        ";

        try
        {
            // 3. Запрос к LLM
            string responseJson = await _llmClient.GetCompletionAsync(prompt, ct);

            // Очищаем JSON от возможных markdown-тегов ```json ... ```
            string cleanJson = CleanJsonOutput(responseJson);

            var extractedData = JsonSerializer.Deserialize<ExtractedFactsDto>(cleanJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (extractedData?.Facts == null || !extractedData.Facts.Any())
            {
                return;
            }

            // 4. Загружаем существующие активные факты пользователя для дедупликации
            var existingFacts = await _db.UserFacts
                .Where(f => f.UserId == userId && f.IsActive)
                .Select(f => f.FactText.ToLower())
                .ToListAsync(ct);

            var newFactEntities = new List<UserFact>();

            foreach (var fact in extractedData.Facts)
            {
                string trimmedFact = fact.Trim();

                // Простая проверка на дубликаты
                if (!existingFacts.Any(ef => ef.Contains(trimmedFact.ToLower()) || trimmedFact.ToLower().Contains(ef)))
                {
                    newFactEntities.Add(new UserFact
                    {
                        UserId = userId,
                        FactText = trimmedFact,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            if (newFactEntities.Any())
            {
                _db.UserFacts.AddRange(newFactEntities);
                await _db.SaveChangesAsync(ct);
                _logger.LogInformation("Extracted and saved {Count} new facts for UserId {UserId}", newFactEntities.Count, userId);
            }
        }
        catch (Exception ex)
        {
            // Фоновая экстракция не должна ломать работу бота, просто логируем ошибку
            _logger.LogError(ex, "Failed to extract facts for UserId {UserId}", userId);
        }
    }

    private static string CleanJsonOutput(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "{\"facts\":[]}";

        var clean = input.Trim();
        if (clean.StartsWith("```json")) clean = clean.Substring(7);
        if (clean.StartsWith("```")) clean = clean.Substring(3);
        if (clean.EndsWith("```")) clean = clean.Substring(0, clean.Length - 3);

        return clean.Trim();
    }
}