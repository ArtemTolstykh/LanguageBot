using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LanguageBot0._0.Services.Llm;

public class LlmResponseDto
{
    [JsonPropertyName("target_language_response")]
    public string TargetLanguageResponse { get; set; } = string.Empty;

    [JsonPropertyName("feedback")]
    public string Feedback { get; set; } = string.Empty;

    // Резервное поле на случай, если JSON не распарсится
    public string Reply => TargetLanguageResponse;
}

public static class LlmResponseParser
{
    public static LlmResponseDto Parse(string rawAiResponse, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(rawAiResponse))
        {
            return new LlmResponseDto { TargetLanguageResponse = "Получен пустой ответ от AI." };
        }

        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var dto = JsonSerializer.Deserialize<LlmResponseDto>(rawAiResponse, options);

            if (dto != null)
            {
                return dto;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка парсинга JSON от DeepSeek. Сырой ответ: {RawResponse}", rawAiResponse);
        }

        // Фолбэк: если AI прислал обычный текст вместо JSON
        return new LlmResponseDto { TargetLanguageResponse = rawAiResponse };
    }

    public static string FormatForTelegram(LlmResponseDto dto, string nativeLanguage)
    {
        var responseText = WebUtility.HtmlEncode(dto.TargetLanguageResponse?.Trim() ?? "");
        var result = responseText;

        if (!string.IsNullOrWhiteSpace(dto.Feedback))
        {
            var feedbackText = WebUtility.HtmlEncode(dto.Feedback.Trim());

            // Если основного ответа нет, выводим только фидбек без переноса строк вначале
            if (string.IsNullOrWhiteSpace(result))
            {
                result = $"<blockquote expandable>💡 <b>Фидбек и разбор ошибок</b>\n\n{feedbackText}</blockquote>";
            }
            else
            {
                result += $"\n\n<blockquote expandable>💡 <b>Фидбек и разбор ошибок</b>\n\n{feedbackText}</blockquote>";
            }
        }

        // Защита от пустого текста: если AI вернул пустые поля
        if (string.IsNullOrWhiteSpace(result))
        {
            result = "👌 Понял вас! Отправьте следующее сообщение для продолжения.";
        }

        return result;
    }
}