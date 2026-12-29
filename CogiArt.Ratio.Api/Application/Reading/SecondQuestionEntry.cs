// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>One stored entry as the second question lists it, under an invented short id.</summary>
/// <param name="State">active, waiting or declined</param>
/// <param name="Text">The sentence on one line</param>
public sealed record SecondQuestionEntry(string State, string Text);
