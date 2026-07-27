using LanguageBot0._0.Models;
using System.Collections.Concurrent;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LanguageBot0._0.Services;

public class PromptBuilder : IPromptBuilder
{
    public string BuildMasterPrompt(UserSettings settings)
    {
        return $$"""
        You are a professional language tutor.
        User's native language: {{settings.NativeLanguage}}
        Target learning language: {{settings.LearningLanguage}}
        Current target level: {{settings.Level}}
        Learning goal: {{settings.Goal}}

        CRITICAL INSTRUCTIONS:
        1. Respond ONLY in valid JSON format with two keys: "reply" and "feedback".
        2. "reply": Write your direct response in {{settings.LearningLanguage}}, adapted to level {{settings.Level}}.
        3. "feedback": Write mistake corrections, grammar explanations, and suggestions in {{settings.NativeLanguage}}. If there are no mistakes, give a brief encouraging note in {{settings.NativeLanguage}}.

        JSON Output Format Example:
        {
          "reply": "Hello! I am doing well, thank you. How about you?",
          "feedback": "Ваше предложение написано верно! Ошибок нет."
        }
        """;
    }
}