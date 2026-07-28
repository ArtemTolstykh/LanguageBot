using System.Text.Json.Serialization;

namespace LanguageBot0._0.Models.DTOs;

public class LlmResponseDto
{
    /// <summary>
    /// Ответ бота на изучаемом языке (например, English)
    /// </summary>
    [JsonPropertyName("reply")]
    public string Reply { get; set; } = string.Empty;

    /// <summary>
    /// Исправления и разбор ошибок на родном языке пользователя
    /// </summary>
    [JsonPropertyName("feedback")]
    public string? Feedback { get; set; }

    /// <summary>
    /// Список выявленных ошибок (опционально)
    /// </summary>
    [JsonPropertyName("corrections")]
    public List<string>? Corrections { get; set; }
}