using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LanguageBot0._0.Entities;

namespace LanguageBot0._0.Models

{
    public class UserSettings
    {
        public long UserId { get; set; }
        public User User { get; set; } = null!;

        public string NativeLanguage { get; set; } = "Русский";
        public string LearningLanguage { get; set; } = "English";
        public string Level { get; set; } = "B1";
        public string Goal { get; set; } = "Разговорная речь";

        public OnboardingStep CurrentStep { get; set; } = OnboardingStep.AwaitingNativeLang;
        public int? OnboardingMessageId { get; set; }
    }
}
