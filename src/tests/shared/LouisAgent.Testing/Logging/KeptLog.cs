using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Testing.Logging;

/// <summary>
/// Every line logged while a test runs, for a test about what the log says. A host takes it as a provider, and the
/// tools, which have no host in a test, log to the one <see cref="OfTheTools"/> makes.
/// </summary>
public sealed class KeptLog : ILoggerFactory, ILoggerProvider, ILogger
{
    private readonly List<KeptLine> _lines = [];

    /// <summary>The log the tools and what runs their programs write to from now on, until it is disposed.</summary>
    public static KeptLog OfTheTools()
    {
        // The host's logging takes the tools' lines when it is first used, so it is used before this takes them over.
        _ = AgentLogging.LoggerFactory;
        var log = new KeptLog();
        PackLog.Use(log);
        return log;
    }

    /// <summary>The lines of this level or worse, so far.</summary>
    public IReadOnlyList<string> LinesFrom(LogLevel level)
    {
        lock (_lines) return [.. _lines.Where(line => line.Level >= level).Select(line => line.Text)];
    }

    /// <inheritdoc cref="ILoggerFactory.CreateLogger" />
    public ILogger CreateLogger(string categoryName) => this;

    /// <summary>Takes no provider, since it keeps every line itself.</summary>
    public void AddProvider(ILoggerProvider provider)
    {
    }

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var line = new KeptLine(logLevel, $"{formatter(state, exception)} {exception}".TrimEnd());
        lock (_lines) _lines.Add(line);
    }

    /// <summary>Gives the tools' lines back to the host's logging.</summary>
    public void Dispose() => PackLog.Use(AgentLogging.LoggerFactory);

    /// <summary>One line, with how bad it is.</summary>
    private sealed record KeptLine(LogLevel Level, string Text);
}
