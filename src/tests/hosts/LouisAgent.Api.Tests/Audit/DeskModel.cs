using LouisAgent.Core.Delegation.Agents;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Audit;

/// <summary>
/// The model the API's audit coverage runs on: told the name of one of the desk's tools, it says so and calls that
/// tool, or asks the desk's agent to when told to ask, and once anything comes back it says it is done.
/// </summary>
/// <remarks>
/// Test double, on the shared <see cref="FakeChatClient"/>: each answer reads only the last message, so an asking chat
/// and the agent it asks run on the same model, in whatever order their requests come. It writes words beside each
/// call, as a model does, so an asked agent that stops on a request for approval has answered its asker, and the
/// request waits for a person rather than being asked over.
/// </remarks>
internal static class DeskModel
{
    /// <summary>The address of the agent that keeps the desk, as an asker names it.</summary>
    public const string DeskAgent = "desk";

    /// <summary>
    /// The model and effort an ask names for the desk's agent, whose file names none: a pair the API runs.
    /// </summary>
    public static readonly (string Model, string Effort) DeskPair = ("haiku", "low");

    /// <summary>The words that make the model ask the desk's agent instead of calling the tool itself.</summary>
    private const string AskWords = "Ask the desk's agent to call";

    /// <summary>More answers than any one fixture's test asks for.</summary>
    private const int Answers = 64;

    /// <summary>The desk's tools, by the names a message gives them.</summary>
    private static readonly string[] DeskTools =
    [
        nameof(HostAuditTools.LookAtTheDesk), nameof(HostAuditTools.TidyTheDesk), nameof(HostAuditTools.ClearTheDesk)
    ];

    /// <summary>A model that answers as this one does, every time it is asked.</summary>
    public static FakeChatClient Create()
    {
        int calls = 0;
        return new FakeChatClient([
            .. Enumerable.Repeat<Func<IList<ChatMessage>, ChatResponse>>(
                messages => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    ReplyTo(messages[^1], Interlocked.Increment(ref calls)))), Answers)
        ]);
    }

    /// <summary>The words that have the model ask the desk's agent to call this tool.</summary>
    public static string AskingFor(string tool) => $"{AskWords} {tool}";

    /// <summary>
    /// A call of the tool a person's words name, or an ask of the desk's agent when they say to ask, each said in
    /// words first; once a call has come back, or no tool is named, that it is done.
    /// </summary>
    private static List<AIContent> ReplyTo(ChatMessage last, int call)
    {
        string? tool = last.Role == ChatRole.User ? DeskTools.FirstOrDefault(last.Text.Contains) : null;
        if (tool is null) return [new TextContent("Done.")];

        string id = $"desk-{call}";
        if (!last.Text.Contains(AskWords))
            return [new TextContent("Seeing to the desk."), new FunctionCallContent(id, tool)];
        var ask = new Dictionary<string, object?>
        {
            ["address"] = DeskAgent,
            ["message"] = tool,
            ["model"] = DeskPair.Model,
            ["effort"] = DeskPair.Effort
        };
        return
        [
            new TextContent("Asking the desk's agent."),
            new FunctionCallContent(id, nameof(AskAgentTools.AskAgent), ask)
        ];
    }
}
