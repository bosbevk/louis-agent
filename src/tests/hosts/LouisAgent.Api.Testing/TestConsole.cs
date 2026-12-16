using LouisAgent.Core.Logging;

namespace LouisAgent.Api.Testing;

/// <summary>
/// The log as a person at the console reads it. Every test shares the one console, so a test that reads it isn't run
/// beside others.
/// </summary>
internal static class TestConsole
{
    /// <summary>Does the work, and hands back its answer with the lines the log wrote meanwhile.</summary>
    public static async Task<(T Answer, string Lines)> ReadWhileAsync<T>(Func<Task<T>> work)
    {
        var original = Console.Error;
        var lines = new StringWriter();
        Console.SetError(lines);
        try
        {
            // The log keeps the console it was set up with, so it is set up again on this one.
            AgentLogging.Configure(null);
            var answer = await work();
            return (answer, lines.ToString());
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
        }
    }
}
