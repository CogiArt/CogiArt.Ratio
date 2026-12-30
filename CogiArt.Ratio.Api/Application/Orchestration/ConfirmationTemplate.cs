// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>The calls the confirmation card can tell in plain words; the UI owns the sentences of each.</summary>
public enum ConfirmationTemplate
{
    DictorDraft = 0,
    DictorSaveDraft = 1,
    DictorReviseDraft = 2,
    VisusSearch = 3,
    VisusWarnings = 4,
}
