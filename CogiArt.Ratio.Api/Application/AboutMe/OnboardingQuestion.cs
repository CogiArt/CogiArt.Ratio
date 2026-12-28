// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>The words by which one fixed question of the onboarding guide is known again, and the field its answer belongs to.</summary>
/// <param name="Kind">The field</param>
/// <param name="Fragment">The part of the question that reads the same with «du» and with «Sie»</param>
/// <param name="BareYesMeans">What a mere «Ja» to this question says, or null where it says nothing</param>
public sealed record OnboardingQuestion(AboutMeKind Kind, string Fragment, string? BareYesMeans = null);
