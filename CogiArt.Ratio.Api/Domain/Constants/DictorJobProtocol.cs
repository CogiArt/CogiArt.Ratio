// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Dictor's job pattern as its MCP tools answer it (read from <c>CogiArt.Dictor.Api/Application/Mcp</c>): a writing tool
/// (<see cref="CreateDraft"/>, <see cref="ReviseDraft"/>) waits server-side for its job and, when the job still runs, answers
/// <c>{"status": "working", "jobId": ...}</c> inside its untrusted frame; <see cref="GetWritingResult"/> with <c>{"jobId": ...}</c> waits
/// again and answers the same way or with the finished round. <see cref="WriteTools"/> start a job (they write), <see cref="JobTools"/>
/// are every tool whose answer can name a working job.
/// </summary>
public static class DictorJobProtocol
{
    public const string CreateDraft = "create_draft";
    public const string ReviseDraft = "revise_draft";
    public const string GetWritingResult = "get_writing_result";
    public const string JobIdKey = "jobId";
    public const string StatusKey = "status";
    public const string StatusWorking = "working";
    public const string StatusDone = "done";

    public static readonly string[] WriteTools = [CreateDraft, ReviseDraft];

    public static readonly string[] JobTools = [.. WriteTools, GetWritingResult];
}
