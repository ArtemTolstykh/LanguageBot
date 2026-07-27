using System.Text;
using LanguageBot0._0.Data;
using LanguageBot0._0.Models;
using Microsoft.EntityFrameworkCore;

namespace LanguageBot0._0.Services;

public class PromptBuilder : IPromptBuilder
{
    private readonly AppDbContext _db;

    public PromptBuilder(AppDbContext db)
    {
        _db = db;
    }

    public async Task<string> BuildMasterPromptAsync(long userId, UserSettings settings, CancellationToken ct = default)
    {
        // 1. Извлекаем активные факты о пользователе из БД
        var activeFacts = await _db.UserFacts
            .Where(f => f.UserId == userId && f.IsActive)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => f.FactText)
            .ToListAsync(ct);

        string factsSection = activeFacts.Any()
            ? string.Join("\n", activeFacts.Select(f => $"- {f}"))
            : "- No facts recorded yet. Learn more about the user naturally during conversation.";

        // 2. Формируем спецификацию для уровня CEFR
        string levelGuidelines = GetLevelGuidelines(settings.Level);

        // 3. Сборка системного промпта
        var prompt = $"""
            You are an expert, friendly, and empathetic language tutor AI.
            Your task is to hold an engaging, natural conversation with the user to help them practice {settings.LearningLanguage}, while correcting their mistakes.

            === STUDENT PROFILE ===
            - Native Language: {settings.NativeLanguage}
            - Learning Language: {settings.LearningLanguage}
            - CEFR Target Level: {settings.Level}
            - Primary Learning Goal: {settings.Goal}

            === KNOWN PERSONAL FACTS ===
            Use these facts naturally when relevant to make the conversation deeply personalized. Do NOT force them unnaturally:
            {factsSection}

            === LEVEL ADAPTATION RULES ({settings.Level}) ===
            {levelGuidelines}

            === RESPONSE STRUCTURE REQUIREMENTS ===
            You MUST structure every response into TWO distinct parts:

            PART 1: TARGET LANGUAGE RESPONSE ({settings.LearningLanguage})
            - Keep the conversation flowing logically based on the user's message.
            - Ask ONE relevant open-ended question at the end to keep the user talking.

            PART 2: FEEDBACK & CORRECTIONS ({settings.NativeLanguage})
            - Written EXCLUSIVELY in the user's native language ({settings.NativeLanguage}).
            - Highlight any grammar, vocabulary, or natural phrasing mistakes in the user's last message.
            - If there are no mistakes, praise their sentence structure briefy.
            """;

        return prompt;
    }

    private static string GetLevelGuidelines(string level)
    {
        return level?.ToUpper() switch
        {
            "A1" or "A2" => """
                - Use basic vocabulary and simple sentence structures (S-V-O).
                - Speak slightly slower/simpler, avoid complex idioms or rare phrasal verbs.
                - Keep explanations in the feedback section very simple and clear.
                """,
            "B1" or "B2" => """
                - Use diverse vocabulary, common idioms, and varied sentence structures.
                - Encourage expressing opinions and detailed descriptions.
                - Provide alternative, more natural ways to phrase their thoughts in feedback.
                """,
            "C1" or "C2" => """
                - Use advanced, nuanced vocabulary, complex grammar, and native-like expressions/idioms.
                - Challenge the user with deeper discussion topics.
                - Focus feedback on subtle stylistic improvements, tone, and advanced collocations.
                """,
            _ => """
                - Adapt vocabulary dynamically to match the user's comprehension.
                """
        };
    }
}