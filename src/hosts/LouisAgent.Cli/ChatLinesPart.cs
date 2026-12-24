using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Cli;

/// <summary>
/// Room for a line above what a person is typing, as a part of the host. The chat in colour then reads the keys itself,
/// so a log message no longer waits for their Enter.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class ChatLinesPart
{
    /// <summary>
    /// Has the chat in colour read the keys itself, at once and for the whole program. Call it after setting
    /// <see cref="Console.InputEncoding"/> and before you put a reader of your own in <see cref="Console.In"/>, which
    /// then still gets every finished line; a chat that is passed by logs a warning and waits for Enter as before.
    /// </summary>
    public static LouisAgentBuilder ChatLines(this LouisAgentBuilder agent)
    {
        agent.Services.TryAddSingleton(KeyboardLines.PutIn());
        return agent;
    }
}
