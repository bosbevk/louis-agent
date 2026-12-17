using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Testing.Audit;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>
/// A real engine with a server's tools, on a made-up model that calls one of them and then says it is done, so a call
/// goes through core's guard, the host's policy and the audit as a chat's does.
/// </summary>
internal sealed class AgentOnAServer(params ServerTool[] tools)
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

    /// <summary>What the model read of its call in the last turn, or nothing while that waits for a person.</summary>
    public FunctionResultContent? Read => Requests.SelectMany(messages => messages)
        .SelectMany(message => message.Contents).OfType<FunctionResultContent>().LastOrDefault();

    /// <summary>A turn in which the model calls the tool with these arguments, and all that was streamed.</summary>
    public async Task<IReadOnlyList<AIContent>> CallAsync(string tool, string arguments = "{}",
        TurnIdentity? identity = null, CancellationToken stop = default)
    {
        // The model's JSON read as the providers' clients read it, so a number stays as it was written.
        var written = JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments);
        var call = new FunctionCallContent("call_1", tool, written);
        string[] texts = Summary is null ? ["done"] : [Summary, "done"];
        var model = new FakeChatClient(
        [
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])),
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

    /// <summary>The model saying this, whatever it was asked.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> Says(string text) =>
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, text));
}
