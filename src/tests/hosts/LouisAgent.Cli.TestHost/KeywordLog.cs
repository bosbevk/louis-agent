using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Cli.TestHost;

/// <summary>
/// Logs in the middle of a reply and then goes on by itself, as the parts of a real program do while a person reads.
/// </summary>
/// <param name="clock">Times the lines that come by themselves.</param>
public sealed class KeywordLog(TimeProvider clock) : IDisposable
{
    /// <summary>How long it waits between two of the lines that come by themselves.</summary>
    public static readonly TimeSpan Between = TimeSpan.FromSeconds(1);

    /// <summary>Core's own logger, which writes to stderr as every part of a program does.</summary>
    private readonly ILogger _log = AgentLogging.For<KeywordLog>();

    /// <summary>Writes the lines that come by themselves; none while nothing waits.</summary>
    private ITimer? _timer;

    /// <summary>
    /// Hands on the pieces of a reply, and logs a line before the second and a message of several rows before the
    /// third. Then it logs a line every second until it is stopped.
    /// </summary>
    public IEnumerable<AIContent> LogBetween(AIContent first, AIContent second, AIContent third)
    {
        yield return first;
        _log.Log(LogLevel.Information, KeywordLogMessage.InTheMiddleOfARow);

        yield return second;
        _log.Log(LogLevel.Warning, KeywordLogMessage.SeveralRows);

        Stop();
        _timer = clock.CreateTimer(_ => _log.Log(LogLevel.Information, KeywordLogMessage.QuestionStillWaits),
            state: null, Between, Between);
        yield return third;
    }

    /// <summary>Ends the lines that come by themselves.</summary>
    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    /// <inheritdoc/>
    public void Dispose() => Stop();
}
