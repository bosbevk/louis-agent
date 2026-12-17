using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Core.Prompting.Providers;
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

    /// <summary>A turn in which the model calls the tool with these arguments, and all that was streamed.</summary>
    public async Task<IReadOnlyList<AIContent>> CallAsync(string tool, string arguments = "{}",
        TurnIdentity? identity = null)
    {
        // The model's JSON read as the providers' clients read it, so a number stays as it was written.
        var written = JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments);
        var call = new FunctionCallContent("call_1", tool, written);
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        AgentEngine engine = Build(model);

        using IDisposable runsAs = TurnIdentity.Use(identity);
        List<AIContent> streamed = [];
        await foreach (ChatResponseUpdate update in engine.StreamPromptAsync(engine.StartConversation(), "look"))
            streamed.AddRange(update.Contents);
        return streamed;
    }

    /// <summary>The engine, with the server's tools among its own.</summary>
    public AgentEngine Build(IChatClient model) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets(tools).WithApprovals(Policy).WithAudit(Audit).Build();
}
