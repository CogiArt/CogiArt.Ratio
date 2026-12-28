// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>The words by which one fixed question of the onboarding guide is known again, and the field its answer belongs to.</summary>
public sealed record OnboardingQuestion(AboutMeKind Kind, string Fragment);
