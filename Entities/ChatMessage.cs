using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Entities
{
    public class ChatMessage
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public long UserId { get; set; }
        public User User { get; set; } = null!;

        // "user", "assistant", "system"
        public string Role { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;

        // Помечаем сообщения, которые уже были обработаны и сжаты в Summary
        public bool IsSummarized { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
