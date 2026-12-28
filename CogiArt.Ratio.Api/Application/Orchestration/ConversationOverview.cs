// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What a card of one conversation can say, all of it read from the runs as they are (no model call): its runs oldest first, when the
/// newest one started, its state, whether it is the current one, whether it asked to write, the app a waiting card is for and until
/// when, the apps to check because the outcome of a write is unknown, whether something asked for did not happen, the owner's first
/// words, Ratio's newest answer (first line each, cut), the text of all messages for the search, and whether the owner closed it (it can
/// be read and deleted, not continued). <see cref="Names"/> gives the owner the names behind placeholders, never a session opened with a
/// recovery code.
/// </summary>
public sealed record ConversationOverview(
    Guid Id, IReadOnlyList<Guid> RunIds, DateTime StartedUtc, bool Current, OrchestrationRunStatus Status, OrchestrationStopReason StopReason,
    bool AsksToWrite, string? WaitingApp, DateTime? DecideByUtc, IReadOnlyList<string> CheckApps, bool SomethingNotDone, string Title,
    string Answer, string SearchText, bool Closed, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string>? Names = null);
