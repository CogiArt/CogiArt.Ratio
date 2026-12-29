// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>Builds the rows of the record of actions.</summary>
public interface IActionCallBuilder
{
    ActionEntry Build(ActionAttempt attempt);

    ActionRun BuildRun(Guid runId, int ownerId, Guid conversationId, DateTime startedUtc);
}
