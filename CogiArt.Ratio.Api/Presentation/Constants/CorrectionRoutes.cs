// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>The owner's answer to the question under a run that changed a draft, and the monthly number of drafts.</summary>
public static class CorrectionRoutes
{
    public const string DraftMonths = "api/memory/draft-months";
    public const string Answer = "api/memory/corrections/{runId:guid}";
}
