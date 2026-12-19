// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// A logger that keeps the level, the exception type and the formatted message of every entry, so a test can assert that a warning was written.
/// </summary>
/// <typeparam name="T">The category</typeparam>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, Type? ExceptionType)> Entries { get; } = [];

    public List<(LogLevel Level, string Message)> Messages { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, exception?.GetType()));
        Messages.Add((logLevel, formatter(state, exception)));
    }
}
