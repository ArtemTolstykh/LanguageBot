using LanguageBot0._0.Models;
using System.Collections.Concurrent;

namespace LanguageBot0._0.Services
{
    public interface IUserService
    {
        UserSettings GetOrCreateSettings(long chatId);
        void ResetOnboarding(long chatId);
    }
}
