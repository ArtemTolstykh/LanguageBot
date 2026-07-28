using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Entities
{
    public class UserFact
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public long UserId { get; set; }
        public User User { get; set; } = null!;

        // Пример: "Работает Python-разработчиком", "Готовится к собеседованию"
        public string FactText { get; set; } = string.Empty;

        // Категория для фильтрации (например: "Work", "Hobby", "Schedule", "Goal")
        public string Category { get; set; } = "General";

        // Флаг на случай, если факт устарел (например, сменил работу)
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
