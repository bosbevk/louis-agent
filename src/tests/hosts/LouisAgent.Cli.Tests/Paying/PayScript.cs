using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Paying;

/// <summary>What a model says and pays, reply by reply, and the engine that plays it.</summary>
internal static class PayScript
{
    /// <summary>A reply that pays these amounts, a call each.</summary>
    public static ChatMessage Pays(params int[] amounts) => new(ChatRole.Assistant, [.. amounts.Select(PayCall)]);

    /// <summary>A reply in words.</summary>
    public static ChatMessage Says(string text) => new(ChatRole.Assistant, text);

    /// <summary>An engine that asks before anything destructive, its model giving these replies in turn.</summary>
    public static AgentEngine Engine(PayTools tools, params ChatMessage[] replies)
    {
        var script = replies.Select<ChatMessage, Func<IList<ChatMessage>, ChatResponse>>(reply =>
            _ => new ChatResponse(reply));
        return On(new FakeChatClient([.. script]), tools);
    }

    /// <summary>The same engine on a model of the test's own.</summary>
    public static AgentEngine On(IChatClient model, PayTools tools) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();

    /// <summary>One call to pay the amount, with an id of its own.</summary>
    private static AIContent PayCall(int amount)
    {
        var arguments = new Dictionary<string, object?> { ["amount"] = amount };
        return new FunctionCallContent($"{Guid.NewGuid():N}", nameof(PayTools.Pay), arguments);
    }
}
