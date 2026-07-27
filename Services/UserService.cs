using LanguageBot0._0.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services
{
    public class UserService : IUserService
    {
        private readonly ConcurrentDictionary<long, UserSettings> _users = new();

        public UserSettings GetOrCreateSettings(long chatId)
        {
            return _users.GetOrAdd(chatId, _ => new UserSettings());
        }

        public void ResetOnboarding(long chatId)
        {
            var settings = GetOrCreateSettings(chatId);
            settings.CurrentStep = OnboardingStep.AwaitingNativeLang;
        }
    }
}
