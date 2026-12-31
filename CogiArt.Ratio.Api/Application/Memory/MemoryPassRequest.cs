// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// What one pass works on.
/// </summary>
/// <param name="OwnerId">The owner</param>
/// <param name="ConversationId">The conversation (for the offers)</param>
/// <param name="OwnerMessages">The segments of the owner's messages of the conversation still in memory, oldest first; the last is the
/// run's own message</param>
/// <param name="AnsweredFields">The fields of «About me» the run's own message answers a fixed question about, without one of the pass itself;
/// never part of the model's input</param>
public sealed record MemoryPassRequest(int OwnerId, Guid ConversationId, IReadOnlyList<IReadOnlyList<MessageSegment>> OwnerMessages,
    IReadOnlyList<AboutMeKind>? AnsweredFields = null);
