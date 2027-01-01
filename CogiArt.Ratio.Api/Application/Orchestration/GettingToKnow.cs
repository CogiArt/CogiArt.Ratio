// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// How far the getting to know is, read only from what Ratio said after its last fixed question, never from the wording of the person.
/// Without the closing words it counts as ended after <see cref="RepliesUntilEnded"/> replies, in case the model words the end its own way.
/// </summary>
public static class GettingToKnow
{
    public const int RepliesUntilEnded = 3;

    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static GettingToKnowState StateOf(IReadOnlyList<RunMessageView> messages) => Walk(messages).State;

    /// <summary>Job and pastime, where the getting to know the person's last message falls into has asked for them; none when Ratio left the
    /// questions over that message, since «About me» is then not offered.</summary>
    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static IReadOnlyList<AboutOwnerField> AskedFields(IReadOnlyList<RunMessageView> messages)
    {
        var before = Walk(messages.Take(messages.ToList().FindLastIndex(message => message.Role == RunMessageRole.Owner)));
        return before.State == GettingToKnowState.UnderWay && StateOf(messages) != GettingToKnowState.Stopped ? before.Asked : [];
    }

    private static (GettingToKnowState State, IReadOnlyList<AboutOwnerField> Asked) Walk(IEnumerable<RunMessageView> messages)
    {
        var state = GettingToKnowState.None;
        var asked = new List<AboutOwnerField>();
        var replies = 0;
        var previous = RunMessageRole.Owner;
        foreach (var message in messages)
        {
            if (message.Role == RunMessageRole.Assistant)
            {
                if (OnboardingQuestions.StillAsks(message.Text))
                {
                    if (state != GettingToKnowState.UnderWay)
                    {
                        asked.Clear();
                    }

                    asked.AddRange(FieldsIn(message.Text));
                    (state, replies) = (GettingToKnowState.UnderWay, 0);
                }
                else if (state != GettingToKnowState.None)
                {
                    // Several messages of one answer are one reply.
                    replies += previous == RunMessageRole.Owner ? 1 : 0;
                    state = After(state, message.Text, replies);
                }
            }

            previous = message.Role;
        }

        return (state, asked);
    }

    private static IEnumerable<AboutOwnerField> FieldsIn(string text) => OnboardingQuestions.All
        .Where(question => text.Contains(question.Fragment, StringComparison.Ordinal))
        .SelectMany(question => question.Kind switch
        {
            AboutMeKind.Occupation => new[] { AboutOwnerField.Occupation },
            AboutMeKind.Hobby => [AboutOwnerField.Hobby],
            _ => [],
        });

    private static GettingToKnowState After(GettingToKnowState state, string reply, int replies) =>
        state == GettingToKnowState.Stopped || reply.Contains(OnboardingQuestions.Stopping, StringComparison.Ordinal) ? GettingToKnowState.Stopped
        : reply.Contains(ConversationSkillsTexts.ClosingMark, StringComparison.Ordinal) || replies >= RepliesUntilEnded ? GettingToKnowState.Ended
        : state;
}
