// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A logger provider that keeps the entries a test host hands to its providers as text, the whole exception included. What the host's
/// log filters drop (such as the MCP SDK's category, which the library switches off) does not arrive here.
/// </summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> _entries = new();

    internal string AllText => string.Join("\n", _entries);

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _entries.Enqueue(formatter(state, exception) + "\n" + exception);

    public void Dispose()
    {
    }
}
