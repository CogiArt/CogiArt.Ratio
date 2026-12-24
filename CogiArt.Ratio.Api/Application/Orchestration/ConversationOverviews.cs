// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Builds the overview of each conversation from its runs: a conversation that works or waits comes first, then the newest. The title
/// is the owner's first own words (pasted text never names a conversation; it is empty when there are none), and a list is cut to
/// <see cref="MaxConversations"/> without dropping an unfinished one.
/// </summary>
public static class ConversationOverviews
{
    public const int MaxConversations = 50;
    public const int MaxLineChars = 160;

    private const char Ellipsis = '…';
    private const string SearchSeparator = "\n";

    /// <param name="conversations">The runs of each conversation, oldest first</param>
    /// <param name="currentRunIds">The runs of the current conversation</param>
    /// <param name="currentOnly">Leave out every conversation but the current one</param>
    public static IReadOnlyList<ConversationOverview> Of(
        IReadOnlyList<IReadOnlyList<OrchestrationRunState>> conversations, IReadOnlyList<Guid> currentRunIds, bool currentOnly) =>
        conversations
            .Select(runs => Overview(runs, runs.Any(run => currentRunIds.Contains(run.Id))))
            .Where(overview => !currentOnly || overview.Current)
            .OrderByDescending(IsUnfinished)
            .ThenByDescending(overview => overview.StartedUtc)
            .Take(MaxConversations)
            .ToList();

    private static bool IsUnfinished(ConversationOverview overview) =>
        overview.Status is OrchestrationRunStatus.Working or OrchestrationRunStatus.AwaitingConfirmation;

    private static ConversationOverview Overview(IReadOnlyList<OrchestrationRunState> runs, bool current)
    {
        var views = runs.Select(run => run.View()).ToList();
        var latest = views[^1];
        var messages = views.SelectMany(view => view.Messages).ToList();
        var waiting = latest.Status == OrchestrationRunStatus.AwaitingConfirmation ? latest.Pending.FirstOrDefault() : null;

        var own = runs.SelectMany(run => run.OwnerSegments).FirstOrDefault(segment => segment.Kind != MessageSegmentKind.Pasted);
        var answer = messages.LastOrDefault(message => message.Role == RunMessageRole.Assistant);

        return new ConversationOverview(
            runs[0].ConversationId,
            runs.Select(run => run.Id).ToList(),
            runs[^1].StartedUtc,
            current,
            latest.Status,
            latest.StopReason,
            runs.Any(run => run.AskedToWrite),
            waiting?.ConnectionName,
            waiting?.ExpiresUtc,
            views.SelectMany(view => view.CallNotices).Where(notice => notice.Kind == CallNoticeKind.OutcomeUnknown)
                .Select(notice => notice.App).Distinct(StringComparer.Ordinal).ToList(),
            latest.CallNotices.Any(notice => notice.Kind is not (CallNoticeKind.OutcomeUnknown or CallNoticeKind.DoneReadInApp))
                || latest.Calls.Any(line => line.Kind == CallLineKind.WriteFailed),
            FirstLine(own?.Text),
            FirstLine(answer?.Text),
            string.Join(SearchSeparator, messages.Select(message => message.Text)));
    }

    private static string FirstLine(string? text)
    {
        var line = text?.Split('\n').Select(part => part.Trim()).FirstOrDefault(part => part.Length > 0) ?? string.Empty;
        if (line.Length <= MaxLineChars)
        {
            return line;
        }

        var cut = char.IsHighSurrogate(line[MaxLineChars - 1]) ? MaxLineChars - 1 : MaxLineChars;
        return line[..cut].TrimEnd() + Ellipsis;
    }
}
