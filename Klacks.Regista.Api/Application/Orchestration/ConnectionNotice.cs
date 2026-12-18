// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// A plain notice about a missing capability, shown in the UI and told to the model.
/// </summary>
/// <param name="Kind">What is missing</param>
/// <param name="App">The app or connection name it is about (empty for the language model)</param>
public sealed record ConnectionNotice(ConnectionNoticeKind Kind, string App);
