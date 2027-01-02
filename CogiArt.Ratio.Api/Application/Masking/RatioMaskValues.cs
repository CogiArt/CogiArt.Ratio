// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Masking;

/// <summary>
/// Ratio's own values for the library's masking: the name of the profile, the name to be called from the house, then the names and
/// postal codes the owner said in the kept conversations or in an entry of the memory about the name or the town. The order is fixed, so a new value
/// comes last. While the house does not answer, the last name it gave counts; when it never answered, the values are not known and no
/// request leaves. A memory that cannot be read is not sent either, so the entries read last are enough then.
/// </summary>
/// <param name="scopes">A scope of its own for each read, because this source lives as long as the app</param>
/// <param name="runs">The kept conversations</param>
/// <param name="logger">Exception types only, never a value</param>
public sealed class RatioMaskValues(IServiceScopeFactory scopes, OrchestrationRunStore runs, ILogger<RatioMaskValues> logger) : ILlmMaskValueSource
{
    private volatile IReadOnlyList<string>? _callName;
    private volatile IReadOnlyList<LlmMaskValue> _remembered = [];

    public async ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (await CallNameAsync(services, cancellationToken) is not { } callName)
        {
            return null;
        }

        var ownerId = services.GetRequiredService<ICurrentOwnerId>().Value;
        var names = new List<string>();
        if (services.GetService<ISharedProfileReader>() is { } profile)
        {
            names.Add((await profile.ReadAsync(cancellationToken)).Name.Trim());
        }

        names.AddRange(callName);
        var heard = runs.Held()
            .Where(run => run.OwnerId == ownerId)
            .OrderBy(run => run.Sequence)
            .GroupBy(run => run.ConversationId)
            .SelectMany(conversation => HeardOwnerValues.Read(ConversationWords.Messages(conversation.ToList())));
        var remembered = await RememberedAsync(services, ownerId, cancellationToken);
        return names.Where(name => name.Length > 0).Select(name => new LlmMaskValue(LlmMaskKind.Name, name))
            .Concat(remembered)
            .Concat(heard)
            .Distinct()
            .ToList();
    }

    private async Task<IReadOnlyList<string>?> CallNameAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var details = await services.GetRequiredService<IAboutMeReader>().ReadAsync(fresh: false, cancellationToken);
        var names = details.AllOf(AboutMeKind.CallName);
        if (names.Count > 0 || !details.Unreachable)
        {
            _callName = names;
        }

        return _callName;
    }

    private async Task<IReadOnlyList<LlmMaskValue>> RememberedAsync(IServiceProvider services, int ownerId, CancellationToken cancellationToken)
    {
        try
        {
            var active = await services.GetRequiredService<IMemoryStore>().ActiveItemsAsync(ownerId, cancellationToken);
            _remembered = active.SelectMany(item => item.AboutField switch
            {
                AboutOwnerField.Name => HeardOwnerValues.NamesInAnswer(item.OriginQuote).Select(name => new LlmMaskValue(LlmMaskKind.Name, name)),
                AboutOwnerField.Town => new[] { item.OriginQuote, item.Text }.SelectMany(HeardOwnerValues.PostalCodes)
                    .Select(code => new LlmMaskValue(LlmMaskKind.Address, code)),
                _ => [],
            }).ToList();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The entries about the name and the town could not be read for the masking ({ExceptionType})", exception.GetType().Name);
        }

        return _remembered;
    }
}
