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
    public const string CodeKey = "code";
    public const string CodeNoModel = "noModel";
    public const string CodeModelFailed = "modelFailed";
    public const string CodeRoundConflict = "roundConflict";
    public const string CodeFailed = "failed";
    public const string CodeTokenRevoked = "tokenRevoked";
    public const string CodeNotFound = "notFound";
    public const string CodeOrderReleased = "orderReleased";
    public const string CodeForeignOrder = "foreignOrder";
    public const string CodeInsertedValues = "insertedValues";
    public const string CodeEmptyText = "emptyText";

    /// <summary>
    /// The text of an answer as Dictor sends it: its untrusted frame first, then the cut at the length limit. So a cut answer still
    /// begins with <see cref="FrameStart"/>, and the first <see cref="FrameDataStart"/> is the frame's own data (inside the notice every
    /// quote is escaped); a finished job's data begins with <see cref="DoneDataStart"/>.
    /// </summary>
    public const string FrameStart = "{\"untrustedExternalContent\":true,\"notice\":\"";

    public const string FrameDataStart = ",\"data\":";
    public const string DoneDataStart = "{\"status\":\"done\"";
    public const string TurnKey = "turn";
    public const string OrderIdKey = "orderId";
    public const string OrderIdFormat = "D";
    public const string DraftKey = "draft";
    public const string TemplateKeyKey = "templateKey";
    public const string TemplateOffer = "offer";
    public const string TemplateLetter = "letter";
    public const string TemplateSlides = "slides";
    public const string TemplateSheet = "sheet";
    public const string QuestionKey = "question";

    public static readonly string[] WriteTools = [CreateDraft, ReviseDraft];

    public static readonly string[] JobTools = [.. WriteTools, GetWritingResult];
}
