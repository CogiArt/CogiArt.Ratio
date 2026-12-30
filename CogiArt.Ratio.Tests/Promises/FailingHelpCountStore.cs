// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Promises;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The real store of the promises, except that counting a use of the help throws.</summary>
public class FailingHelpCountStore : DispatchProxy
{
    private IPromiseStore store = null!;

    /// <summary>Puts this store in place of the real one.</summary>
    internal static void Register(IServiceCollection services)
    {
        services.RemoveAll<IPromiseStore>();
        services.AddScoped(provider =>
        {
            var proxy = Create<IPromiseStore, FailingHelpCountStore>();
            ((FailingHelpCountStore)(object)proxy).store = ActivatorUtilities.CreateInstance<PromiseStore>(provider);
            return proxy;
        });
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod!.Name == nameof(IPromiseStore.NoteHelpAsync)
            ? Task.FromException(new InvalidOperationException("The count cannot be written."))
            : targetMethod.Invoke(store, args);
}
