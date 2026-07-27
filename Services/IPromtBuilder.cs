using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LanguageBot0._0.Models;
using System.Collections.Concurrent;

namespace LanguageBot0._0.Services
{
    public interface IPromptBuilder
    {
        string BuildMasterPrompt(UserSettings settings);
    }
}
