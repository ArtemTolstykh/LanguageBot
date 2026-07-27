using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Entities
{
    public class TokenUsageLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public long UserId { get; set; }
        public User User { get; set; } = null!;

        public string Model { get; set; } = "deepseek-v4-flash";

        // Метрики токенов
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
        public int TotalTokens => PromptTokens + CompletionTokens;

        // Расчетная стоимость запроса в USD (считаем на лету по тарифам API)
        public decimal EstimatedCostUsd { get; set; }

        // Технические метрики
        public long LatencyMs { get; set; } // Время ответа API в миллисекундах
        public bool IsSuccess { get; set; } = true;
        public string? ErrorMessage { get; set; }

        // Назначение запроса: "chat", "summarization", "fact_extraction", "validation"
        public string RequestType { get; set; } = "chat";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
