// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.AboutMe;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Which fixed question of the getting to know is open at a place of the conversation: the one Ratio asked last, also when Ratio has
/// since only replied to questions of the person, since the guide never repeats it. The closing words or the ones that stop the
/// questions end it. A message counts as a question when it ends with a question mark or its last sentence starts like one, as spoken
/// words often come without the mark; in doubt it counts as an answer.
/// </summary>
public static partial class GettingToKnow
{
    /// <param name="messages">The messages of the conversation, oldest first</param>
    /// <param name="end">The place in the conversation: only the messages before it are looked at</param>
    /// <returns>The index of Ratio's message with the open question, or null</returns>
    public static int? OpenQuestion(IReadOnlyList<RunMessageView> messages, int end)
    {
        for (var index = end - 1; index >= 0; index--)
        {
            var message = messages[index];
            if (message.Role == RunMessageRole.Assistant)
            {
                if (OnboardingQuestions.StillAsks(message.Text))
                {
                    return index;
                }

                if (message.Text.Contains(ConversationSkillsTexts.ClosingMark, StringComparison.Ordinal)
                    || message.Text.Contains(OnboardingQuestions.Stopping, StringComparison.Ordinal))
                {
                    return null;
                }
            }
            else if (!Asks(AboutMePrefillReader.Speech(message)))
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>The fields of «About me» the newest message of the owner answers that the memory pass has no field for: job or pastime.</summary>
    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static IReadOnlyList<AboutMeKind> AnsweredFields(IReadOnlyList<RunMessageView> messages)
    {
        var answer = messages.Count - 1;
        while (answer >= 0 && messages[answer].Role != RunMessageRole.Owner)
        {
            answer--;
        }

        return OpenQuestion(messages, answer) is { } question
            ? AboutMePrefillReader.AskedBefore(messages, question + 1)?.Kind switch
            {
                AboutMeKind.Occupation => [AboutMeKind.Occupation],
                AboutMeKind.Hobby => [AboutMeKind.Hobby, AboutMeKind.Interest],
                _ => [],
            }
            : [];
    }

    internal static bool Asks(string speech) => Question().IsMatch(speech);

    [GeneratedRegex(
        @"\?\s*$|(?:^|[.!?]\s)\s*(?:(?:und|aber)\s+)?(?:(?:wozu|warum|wieso|weshalb|wer)\b|(?:was|wie|wo)\b[^.!?]*\b(?:du|dir|dich|sie|ihnen|das)\b)[^.!?]*[.!]?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Question();
}
