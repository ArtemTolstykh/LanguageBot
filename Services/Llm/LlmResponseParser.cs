using System.Text.Json;
using LanguageBot0._0.Models.DTOs;
using Microsoft.Extensions.Logging;

namespace LanguageBot0._0.Services.Llm;

public static class LlmResponseParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Безопасно парсит JSON от LLM. Если JSON невалидный, заворачивает весь сырой текст в Reply.
    /// </summary>
    public static LlmResponseDto Parse(string rawResponse, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
        {
            return new LlmResponseDto { Reply = "⚠️ Получен пустой ответ от AI." };
        }

        try
        {
            // 1. Очищаем от возможного обёртывания в markdown-код ```json ... ```
            var cleanedJson = CleanJsonString(rawResponse);

            // 2. Пробуем десериализовать
            var dto = JsonSerializer.Deserialize<LlmResponseDto>(cleanedJson, JsonOptions);

            if (dto != null && !string.IsNullOrWhiteSpace(dto.Reply))
            {
                return dto;
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Не удалось распарсить JSON от LLM. Используем fallback. Сырой ответ: {Raw}", rawResponse);
        }

        // Fallback: если модель ответила обычной строкой вместо JSON
        return new LlmResponseDto
        {
            Reply = rawResponse.Trim()
        };
    }

    /// <summary>
    /// Форматирует DTO в красивый текст для Telegram
    /// </summary>
    public static string FormatForTelegram(LlmResponseDto dto, string nativeLanguage)
    {
        var sb = new System.Text.StringBuilder();

        // 1. Ответ на изучаемом языке
        sb.AppendLine("💬 *Ответ:*");
        sb.AppendLine(EscapeMarkdownExceptBold(dto.Reply));

        // 2. Разбор ошибок / Фидбек (если есть)
        if (!string.IsNullOrWhiteSpace(dto.Feedback))
        {
            sb.AppendLine();
            sb.AppendLine($"📝 *Разбор ({EscapeMarkdownExceptBold(nativeLanguage)}):*");
            sb.AppendLine(EscapeMarkdownExceptBold(dto.Feedback));
        }

        // 3. Дополнительные исправления (если выделены списком)
        if (dto.Corrections != null && dto.Corrections.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("🎯 *Замечания:*");
            foreach (var corr in dto.Corrections)
            {
                sb.AppendLine($"• {EscapeMarkdownExceptBold(corr)}");
            }
        }

        return sb.ToString();
    }

    private static string CleanJsonString(string input)
    {
        var text = input.Trim();

        // Удаляем ```json и ```
        if (text.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
        {
            text = text.Substring(7);
        }
        else if (text.StartsWith("```"))
        {
            text = text.Substring(3);
        }

        if (text.EndsWith("```"))
        {
            text = text.Substring(0, text.Length - 3);
        }

        return text.Trim();
    }

    private static string EscapeMarkdownExceptBold(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text
            .Replace("_", "\\_")
            .Replace("`", "\\`")
            .Replace("[", "\\[");
    }
}