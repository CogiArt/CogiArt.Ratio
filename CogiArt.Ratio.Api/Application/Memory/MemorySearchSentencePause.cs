// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Which models get no call for a search sentence for a while (singleton, process memory): after several calls in a row for one
/// model id that gave no sentence (too slow, unusable or failed). A made sentence ends the row; a cancelled run counts as nothing.
/// </summary>
/// <param name="clock">The time source of the pause</param>
public sealed class MemorySearchSentencePause(TimeProvider clock)
{
    private readonly Lock _sync = new();
    private readonly Dictionary<string, int> _misses = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _until = new(StringComparer.Ordinal);

    public bool Holds(string modelId)
    {
        lock (_sync)
        {
            return _until.TryGetValue(modelId, out var until) && clock.GetUtcNow() < until;
        }
    }

    public void Missed(string modelId)
    {
        lock (_sync)
        {
            var row = _misses.GetValueOrDefault(modelId) + 1;
            if (row < MemoryMeaningLimits.SentenceMissesBeforePause)
            {
                _misses[modelId] = row;
                return;
            }

            _misses.Remove(modelId);
            _until[modelId] = clock.GetUtcNow() + MemoryMeaningLimits.SentencePause;
        }
    }

    public void Made(string modelId)
    {
        lock (_sync)
        {
            _misses.Remove(modelId);
        }
    }
}
