// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>How waiting for a Dictor job ended.</summary>
/// <param name="Result">The last answer that says something about the job</param>
/// <param name="Notice">What the owner has to be told about the job, or null</param>
/// <param name="JobId">The job's number when it is known and its end is not</param>
public sealed record JobWaitResult(McpClientCallResult Result, CallNoticeKind? Notice, Guid? JobId = null);
