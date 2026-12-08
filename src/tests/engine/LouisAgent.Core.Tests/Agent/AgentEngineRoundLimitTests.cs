using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// After 10 tool rounds FunctionInvokingChatClient sends one last request without tools. Claude rejects a changed tool
/// list once its thinking blocks are in the history, so the engine puts the tools back with tool mode None.
/// </summary>
public class AgentEngineRoundLimitTests
{
    /// <summary>An engine on the model given, with or without tools.</summary>
    private static AgentEngine Engine(IChatClient client, bool supportsTools = true) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client, TestPaths.Agent(),
                new EngineLimits())
            .WithSupportsTools(supportsTools).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>
    /// A model that asks for a tool on every request, so the loop always runs into its limit; what's given runs as each
    /// request arrives, with its number.
    /// </summary>
    private static FakeChatClient NeverStopsCallingTools(Action<int>? onRequest = null) => new(Enumerable.Range(1, 15)
        .Select<int, Func<IList<ChatMessage>, ChatResponse>>(i => _ =>
        {
            onRequest?.Invoke(i);
            return new ChatResponse(new ChatMessage(
                ChatRole.Assistant,
                [
                    new FunctionCallContent($"call_{i}", "GetToday", new Dictionary<string, object?>()),
                ]));
        })
        .ToArray());

    /// <summary>
    /// The engine's tools change mid-turn; past the limit, the final request still sends the conversation's list, not
    /// the engine's, with tool mode None.
    /// </summary>
    [Test]
    public async Task PastTheRoundLimit_AfterTheEnginesToolsChanged_FinalRequestSendsTheConversationsList()
    {
        AgentEngine engine = null!;
        var client = NeverStopsCallingTools(onRequest: i =>
        {
            if (i == 2) engine.KeepOnlyTool("GetToday");
        });
        engine = Engine(client);

        await engine.ProcessPromptAsync(engine.StartConversation(), "go");

        Assert.That(engine.Tools.Select(t => t.Name), Is.EqualTo(new[] { "GetToday" }), "the engine changed");
        Assert.That(client.ToolNamesSent[^1], Is.EqualTo(client.ToolNamesSent[0]), "the final request didn't");
        Assert.That(client.Requests[^1].Options!.ToolMode, Is.EqualTo(ChatToolMode.None));
    }

    /// <summary>
    /// Streamed, the same: the turn's tools stay current across every step of the stream, to the final request.
    /// </summary>
    [Test]
    public async Task Streamed_PastTheRoundLimit_AfterTheEnginesToolsChanged_FinalRequestSendsTheConversationsList()
    {
        AgentEngine engine = null!;
        var client = NeverStopsCallingTools(onRequest: i =>
        {
            if (i == 2) engine.KeepOnlyTool("GetToday");
        });
        engine = Engine(client);

        await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "go"))
        {
        }

        Assert.That(client.ToolNamesSent[^1], Is.EqualTo(client.ToolNamesSent[0]));
    }

    /// <summary>Streamed past the limit, the last request still sends the tools, with tool mode None.</summary>
    [Test]
    public async Task StreamPrompt_PastTheRoundLimit_FinalRequestKeepsTheToolsWithModeNone()
    {
        var client = NeverStopsCallingTools();
        var engine = Engine(client);

        await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "go"))
        {
        }

        Assert.That(client.Requests, Has.Count.EqualTo(11), "10 rounds, then the final request");
        ChatOptions final = client.Requests[^1].Options!;
        Assert.That(final.Tools!.Select(t => t.Name), Is.EqualTo(engine.Tools.Select(t => t.Name)),
            "the same tool list");
        Assert.That(final.ToolMode, Is.EqualTo(ChatToolMode.None), "but no tool can be called");
    }

    /// <summary>Answered whole, the same.</summary>
    [Test]
    public async Task ProcessPrompt_PastTheRoundLimit_FinalRequestKeepsTheToolsWithModeNone()
    {
        var client = NeverStopsCallingTools();
        var engine = Engine(client);

        await engine.ProcessPromptAsync(engine.StartConversation(), "go");

        Assert.That(client.Requests[^1].Options!.Tools, Has.Count.EqualTo(engine.Tools.Count));
        Assert.That(client.Requests[^1].Options!.ToolMode, Is.EqualTo(ChatToolMode.None));
    }

    /// <summary>The rounds before the limit go out as they always did.</summary>
    [Test]
    public async Task StreamPrompt_RoundsBeforeTheLimit_AreUnchanged()
    {
        var client = NeverStopsCallingTools();
        var engine = Engine(client);

        await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "go"))
        {
        }

        Assert.That(client.Requests.Take(10).Select(r => r.Options!.ToolMode), Is.All.EqualTo(ChatToolMode.Auto));
    }

    /// <summary>For a model without tools there is nothing to put back.</summary>
    [Test]
    public void KeepToolsOnFinalRequest_ModelWithoutToolSupport_LeavesTheRequestAlone()
    {
        var engine = Engine(new FakeChatClient(), supportsTools: false);
        var options = new ChatOptions { MaxOutputTokens = 100 };

        Assert.That(engine.Guards.KeepToolsOnFinalRequest(options), Is.SameAs(options));
    }

    /// <summary>The tools go back on a copy of the options, never on the caller's own.</summary>
    [Test]
    public void KeepToolsOnFinalRequest_DoesNotChangeTheCallersOptions()
    {
        var engine = Engine(new FakeChatClient());
        var options = new ChatOptions { MaxOutputTokens = 100 };

        ChatOptions? final = engine.Guards.KeepToolsOnFinalRequest(options);

        Assert.That(final, Is.Not.SameAs(options));
        Assert.That(options.Tools, Is.Null);
        Assert.That(final!.MaxOutputTokens, Is.EqualTo(100), "everything else is kept");
    }
}
