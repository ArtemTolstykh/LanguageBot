using LanguageBot0._0.Models;

namespace LanguageBot0._0.Services;

public interface IPromptBuilder
{
    Task<string> BuildMasterPromptAsync(long userId, UserSettings settings, CancellationToken ct = default);
}