// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Scripts;

/// <summary>What one script run of <see cref="ScriptSandbox"/> ended with: exit code and standard plus error output.</summary>
internal sealed record ScriptRun(int ExitCode, string Output);
