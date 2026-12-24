using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Cli;

/// <summary>
/// Room above a message a person is typing, as a part of the host: for a line of your program's, which it shows with
/// <see cref="Lines.ChatLines"/>, and for a log message, neither of which then waits for their Enter in the chat in
/// colour. At a question both wait for the person's answer.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class ChatLinesPart
{
    /// <summary>
    /// Has the chat in colour read the keys itself, at once and for the whole program, and gives your program the
    /// <see cref="Lines.ChatLines"/> of this host's chat. Call it after setting <see cref="Console.InputEncoding"/> and
    /// before you put a reader of your own in <see cref="Console.In"/>, which then still gets every finished line; a
    /// chat that is passed by logs a warning and waits for Enter as before.
    /// </summary>
    public static LouisAgentBuilder ChatLines(this LouisAgentBuilder agent)
    {
        agent.Services.TryAddSingleton(KeyboardLines.PutIn());
        // One for each host and not for the process: its lines belong in the chat this host runs.
        agent.Services.TryAddSingleton(new Lines.ChatLines());
        return agent;
    }
}
