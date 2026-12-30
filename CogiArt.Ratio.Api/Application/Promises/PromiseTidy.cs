// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>The daily tidy of the promises, called by the app's daily housekeeping; it asks no switch.</summary>
/// <param name="scopes">Creates the scope of the database step</param>
public sealed class PromiseTidy(IServiceScopeFactory scopes)
{
    public async Task TidyAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPromiseStore>().TidyAsync(cancellationToken);
    }
}
