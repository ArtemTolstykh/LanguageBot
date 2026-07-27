using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Models
{
    public enum OnboardingStep
    {
        Completed,              // Настройка завершена (режим чата)
        AwaitingNativeLang,     // Ожидание выбора родного языка (кнопка)
        AwaitingNativeLangText, // Ожидание ввода родного языка вручную
        AwaitingLearningLang,   // Ожидание выбора изучаемого языка
        AwaitingLevel,          // Ожидание выбора уровня (A1-C2)
        AwaitingGoal,           // Ожидание выбора цели
        AwaitingGoalText        // Ожидание ввода цели вручную
    }
}
