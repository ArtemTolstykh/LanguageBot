using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Entities
{
    public class ConversationSummary
    {
        public long UserId { get; set; }
        public User User { get; set; } = null!;

        // Текст сжатого контекста прошлых бесед
        public string SummaryText { get; set; } = string.Empty;

        // Счётчик сжатых сообщений
        public int TotalMessagesSummarized { get; set; } = 0;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
