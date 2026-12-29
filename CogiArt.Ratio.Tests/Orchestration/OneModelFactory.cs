// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>Resolves one given model, or none, and keeps the tasks it was asked for.</summary>
internal sealed class OneModelFactory(ConfiguredLlm? model) : ILlmProviderFactory
{
    internal List<string> Tasks { get; } = [];

    public Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken) => Task.FromResult(model);

    public Task<ConfiguredLlm?> ResolveForTaskAsync(string taskKey, CancellationToken cancellationToken)
    {
        Tasks.Add(taskKey);
        return Task.FromResult(model);
    }
}
