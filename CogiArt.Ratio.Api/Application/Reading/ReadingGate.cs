// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// What every reading of stored messages shares: at most one at work for an owner, ending it, and the look directly before every call.
/// Each runner holds a gate of its own, so ending or running one reading never touches another; it is not a registered service.
/// </summary>
/// <param name="model">Resolves the model anew before every call</param>
/// <param name="logger">The runner's logger</param>
public sealed class ReadingGate(ReadingModel model, ILogger logger)
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _atWork = new();

    /// <summary>Whether a reading of the owner is at work and was not ended.</summary>
    /// <param name="ownerId">The owner</param>
    public bool IsAtWork(int ownerId) => _atWork.TryGetValue(ownerId, out var source) && !source.IsCancellationRequested;

    /// <summary>Ends the owner's reading at work, if any: nothing more is sent and nothing more is stored.</summary>
    /// <param name="ownerId">The owner</param>
    public void Cancel(int ownerId)
    {
        if (_atWork.TryGetValue(ownerId, out var source))
        {
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException)
            {
                logger.LogDebug("The reading had already ended");
            }
        }
    }

    /// <summary>Runs the reading unless one of the owner is at work.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="read">The reading; its token ends with <see cref="Cancel"/> and with the app</param>
    /// <param name="stopping">Cancelled when the app stops</param>
    public async Task<ReadingAttempt> RunAsync(
        int ownerId, Func<CancellationToken, Task<ReadingAttempt>> read, CancellationToken stopping)
    {
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        if (!_atWork.TryAdd(ownerId, cancelled))
        {
            return ReadingAttempt.Busy;
        }

        try
        {
            return await read(cancelled.Token);
        }
        catch (OperationCanceledException) when (cancelled.IsCancellationRequested)
        {
            return ReadingAttempt.Cancelled;
        }
        finally
        {
            _atWork.TryRemove(ownerId, out _);
        }
    }

    /// <summary>
    /// Asked directly before every call: the switch with its beginning and the receiving model, both read anew. When the switch is off
    /// or was set again, or another provider or model would answer than at the start, the reading is cancelled and this throws.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="since">The beginning of the switch when the reading started</param>
    /// <param name="first">The model the reading started with</param>
    /// <param name="switchedSince">Reads the switch's beginning from the store; null while it is off</param>
    /// <param name="cancellationToken">The reading's token</param>
    public async Task<ConfiguredLlm> PassAsync(
        int ownerId, DateTime since, ConfiguredLlm first, Func<Task<DateTime?>> switchedSince, CancellationToken cancellationToken)
    {
        var beginning = await switchedSince();
        var now = await model.ResolveAsync(cancellationToken);
        if (beginning != since || now is null || Receiver(now) != Receiver(first))
        {
            Cancel(ownerId);
            throw new OperationCanceledException(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return now;
    }

    private static (string, string?, string?, string?, string) Receiver(ConfiguredLlm llm) =>
        (llm.Provider.ProviderName, llm.ProviderName, llm.ProviderAddress, llm.LocalCandidateBaseUrl, llm.ApiModelId);
}
