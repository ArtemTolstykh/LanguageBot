using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using LanguageBot0._0.Models.DTOs;
using LanguageBot0._0.Services.Llm; // Ваш клиент взаимодействия с DeepSeek
using Microsoft.EntityFrameworkCore;

namespace LanguageBot0._0.Services;

public interface IConversationService
{
    Task SaveMessageAsync(long userId, string role, string content, CancellationToken ct = default);
    Task<List<ChatMessageDto>> GetContextMessagesAsync(long userId, CancellationToken ct = default);
    Task CheckAndSummarizeIfNeededAsync(long userId, CancellationToken ct = default);
}
