// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Secrets;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>Hands the key of the environment to the client in memory alone: nothing is written, not even encrypted.</summary>
/// <param name="variable">The name of the environment variable</param>
internal sealed class EnvironmentKey(string variable) : ISecretProtector
{
    public string Protect(string plaintext) => throw new NotSupportedException();

    public string Unprotect(string ciphertext) => Environment.GetEnvironmentVariable(variable) ?? string.Empty;
}
