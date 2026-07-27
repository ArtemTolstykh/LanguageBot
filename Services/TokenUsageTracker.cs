using LanguageBot0._0.Data;
using LanguageBot0._0.Entities;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services
{
    public class TokenUsageTracker : ITokenUsageTracker
    {
        private readonly AppDbContext _db;
        private readonly ILogger<TokenUsageTracker> _logger;

        // Актуальные цены DeepSeek (USD за 1k токенов)
        // По желанию можно вынести в appsettings.json
        private const decimal PromptCostPer1k = 0.00014m;     // $0.14 / 1M tokens
        private const decimal CompletionCostPer1k = 0.00028m; // $0.28 / 1M tokens

        public TokenUsageTracker(AppDbContext db, ILogger<TokenUsageTracker> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task LogUsageAsync(
            long userId,
            string model,
            string requestType,
            int promptTokens,
            int completionTokens,
            long latencyMs,
            bool isSuccess = true,
            string? errorMessage = null)
        {
            // Расчет стоимости
            var estimatedCost = ((promptTokens / 1000m) * PromptCostPer1k) +
                                ((completionTokens / 1000m) * CompletionCostPer1k);

            var logEntry = new TokenUsageLog
            {
                UserId = userId,
                Model = model,
                RequestType = requestType, // "chat", "summarization", "fact_extraction"
                PromptTokens = promptTokens,
                CompletionTokens = completionTokens,
                EstimatedCostUsd = estimatedCost,
                LatencyMs = latencyMs,
                IsSuccess = isSuccess,
                ErrorMessage = errorMessage,
                CreatedAt = DateTime.UtcNow
            };

            _db.TokenUsageLogs.Add(logEntry);
            await _db.SaveChangesAsync();

            _logger.LogInformation(
                "User {UserId} | Type: {Type} | Tokens: {Total} ({Cost:F5}$) | Latency: {Latency}ms",
                userId, requestType, promptTokens + completionTokens, estimatedCost, latencyMs);
        }
    }
}
