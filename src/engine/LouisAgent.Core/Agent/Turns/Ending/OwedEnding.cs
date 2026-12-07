using System.Diagnostics;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Telemetry;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent.Turns.Ending;

/// <summary>
/// One turn's ending tool: whether its answer still owes the tool its identity ends each answer with, and the request
/// that asks the model for it, as often as the turn's limit allows before the turn fails.
/// </summary>
/// <param name="choice">How this model is asked for a tool: made to call it, or left to choose.</param>
/// <param name="tools">The turn's scope, where the owed tool is set so the guard runs only it meanwhile.</param>
/// <param name="asks">How many times the model is asked before the turn fails.</param>
/// <param name="span">The turn's span, marked failed when the tool never comes.</param>
internal sealed class OwedEnding(IOwedToolChoice choice, TurnTools tools, int asks, Activity? span)
{
    /// <summary>The ending's own line: a tool that never came.</summary>
    private static readonly ILogger Log = AgentLogging.For<OwedEnding>();

    /// <summary>How many times this turn asked for the tool so far.</summary>
    private int _asked;

    /// <summary>
    /// The tool the running identity ends each answer with, when no call of it in this answer worked and the turn has
    /// it; none otherwise.
    /// </summary>
    internal static string? Owed(IReadOnlyList<ChatResponseUpdate> updates, ChatOptions options, string userInput)
    {
        if (TurnIdentity.Current?.EndsEachAnswerWith is not { } tool) return null;
        // The person said stop: the answer says goodbye and owes nothing.
        if (TurnEnding.Stopped(userInput, TurnIdentity.Current.StopsOn)) return null;
        var answer = updates.SelectMany(u => u.Contents).ToList();
        var calls = answer.OfType<FunctionCallContent>().ToList();
        // Only a call that worked pays what is owed: a refused one ended nothing.
        if (TurnEnding.Worked(answer, tool)) return null;
        // An answer that ended the turn with another tool, such as a form, is closed: nothing beside it.
        if (TurnEnding.Ended(answer, options.Tools)) return null;
        // An answer that asked another agent owes nothing: that agent may be waiting for the person.
        if (calls.Any(call => call.Name == nameof(AskAgentTools.AskAgent))) return null;
        return options.Tools?.Any(t => t.Name == tool) == true ? tool : null;
    }

    /// <summary>
    /// Asks the model again for the owed tool, from the turn's own options: a notice that ends the request, as the
    /// API wants it to, and the request this model takes. Once the asks are spent the turn fails instead.
    /// </summary>
    internal ChatOptions Ask(Conversation conversation, ChatOptions turn, string tool)
    {
        if (_asked >= asks) Fail(tool);

        var owedTool = new EndWithToolHoles(tool);
        var notice = _asked == 0 ? AgentToolMessage.EndWithTool : AgentToolMessage.EndWithToolAgain;
        conversation.Add(new ChatMessage(ChatRole.User, MessageText.Format(notice, owedTool)));
        _asked++;
        tools.Owed = tool;
        return choice.Ask(turn, tool);
    }

    /// <summary>
    /// Fails the turn for a tool that never came: logged, marked on the span, and thrown to the host.
    /// </summary>
    private void Fail(string tool)
    {
        var missing = new OwedToolMissingHoles(tool, asks);
        Log.Log(LogLevel.Warning, AgentLogMessage.OwedToolMissing, missing);
        var failed = new OwedToolMissingException(tool, asks);
        TurnSpans.Fail(span, failed);
        throw failed;
    }
}
