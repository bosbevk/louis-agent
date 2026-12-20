using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Testing.Audit;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>
/// A real engine with a server's tools, on a made-up model that calls them one after another and then says it is done,
/// so a call goes through core's guard, the host's policy and the audit as a chat's does.
/// </summary>
internal sealed class AgentOnAServer(params AIFunction[] tools)
{
    /// <summary>The host's rule for what runs: the default one until a test names another.</summary>
    public IApprovalPolicy Policy { get; init; } = AskBeforeDestructive.Instance;

    /// <summary>The audit record the engine keeps.</summary>
    public InMemoryAuditSink Audit { get; } = new();

    /// <summary>Where calls are recorded and played back from, for a test about that.</summary>
    public ReplayStore? Replay { get; init; }

    /// <summary>What the model says when it is asked to sum up a long answer, for a test that has one.</summary>
    public string? Summary { get; init; }

    /// <summary>What the model was sent in the last turn, a request at a time.</summary>
    public IReadOnlyList<IReadOnlyList<ChatMessage>> Requests { get; private set; } = [];

    /// <summary>
    /// What the model read of its last call in the last turn, or nothing while that waits for a person.
    /// </summary>
    public FunctionResultContent? Read => Results.Count == 0 ? null : Results[^1];

    /// <summary>What the model read of each of its calls in the last turn, in the order they were made.</summary>
    public IReadOnlyList<FunctionResultContent> Results => Requests.Count == 0
        ? []
        : [.. Requests[^1].SelectMany(message => message.Contents).OfType<FunctionResultContent>()];

    /// <summary>A turn in which the model calls the tool with these arguments, and all that was streamed.</summary>
    public Task<IReadOnlyList<AIContent>> CallAsync(string tool, string arguments = "{}",
        TurnIdentity? identity = null, CancellationToken stop = default) =>
        CallEachAsync([[new ToolCall(tool, arguments)]], identity, stop);

    /// <summary>
    /// A turn in which the model makes these calls, a round of them at a time, in the order given, and all that was
    /// streamed.
    /// </summary>
    public async Task<IReadOnlyList<AIContent>> CallEachAsync(IReadOnlyList<IReadOnlyList<ToolCall>> rounds,
        TurnIdentity? identity = null, CancellationToken stop = default)
    {
        string[] texts = Summary is null ? ["done"] : [Summary, "done"];
        var model = new FakeChatClient(
        [
            .. rounds.Select(Calls),
            .. texts.Select(Says),
        ]);
        AgentEngine engine = Build(model);

        using IDisposable runsAs = TurnIdentity.Use(identity);
        List<AIContent> streamed = [];
        IAsyncEnumerable<ChatResponseUpdate> turn =
            engine.StreamPromptAsync(engine.StartConversation(), "look", cancellationToken: stop);
        await foreach (ChatResponseUpdate update in turn) streamed.AddRange(update.Contents);
        Requests = [.. model.Requests.Select(request => request.Messages)];
        return streamed;
    }

    /// <summary>The engine, with the server's tools among its own.</summary>
    public AgentEngine Build(IChatClient model) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets(tools).WithApprovals(Policy).WithAudit(Audit).WithReplay(Replay).Build();

    /// <summary>The model making this round of calls, each with an id of its own, whatever it was asked.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Calls(IReadOnlyList<ToolCall> round, int number)
    {
        // The model's JSON read as the providers' clients read it, so a number stays as it was written.
        List<AIContent> calls =
        [
            .. round.Select((call, place) => new FunctionCallContent($"call_{number + 1}_{place + 1}", call.Tool,
                JsonSerializer.Deserialize<Dictionary<string, object?>>(call.Arguments)))
        ];
        return _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, calls));
    }

    /// <summary>The model saying this, whatever it was asked.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says(string text) =>
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>One call the made-up model makes: the tool's name and the JSON of its arguments.</summary>
    public sealed record ToolCall(string Tool, string Arguments = "{}");
}
