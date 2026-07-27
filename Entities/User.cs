using LanguageBot0._0.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Entities
{
    public class User
    {
        // Telegram Chat ID используем как главный ключ
        public long Id { get; set; }

        public string? Username { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastActiveAt { get; set; } = DateTime.UtcNow;

        // Навигационные свойства
        public UserSettings Settings { get; set; } = null!;
        public ConversationSummary? Summary { get; set; }
        public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
        public ICollection<UserFact> Facts { get; set; } = new List<UserFact>();
        public ICollection<TokenUsageLog> TokenLogs { get; set; } = new List<TokenUsageLog>();
    }
}
