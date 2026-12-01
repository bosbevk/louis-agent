using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// Keeps every line a class logs, with its level, so a test can ask what was said. A round logs from a thread of its
/// own, so the lines are kept in a queue that any thread may add to.
/// </summary>
internal sealed class RecordedLog<T> : ILogger<T>
{
    /// <summary>Each line logged, with its level, in the order it came.</summary>
    public ConcurrentQueue<(LogLevel Level, string Line)> Lines { get; } = new();

    /// <summary>No scope is kept: a test reads the lines alone.</summary>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <summary>Every level is kept, so a test sees whatever the class said.</summary>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <summary>Keeps the line as the log would write it, with its level.</summary>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Lines.Enqueue((logLevel, formatter(state, exception)));
}
