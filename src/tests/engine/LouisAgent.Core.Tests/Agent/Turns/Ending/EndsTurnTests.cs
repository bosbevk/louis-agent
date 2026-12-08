using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns.Ending;

/// <summary>
/// A tool that asks the visitor ends the turn once it succeeds, so the model waits for their answer instead of running
/// on to the next stop and offering again with no click from them; a refused call doesn't, so the model can put it
/// right.
/// </summary>
public class EndsTurnTests
{
    /// <summary>A tool that asks the visitor, as the site pack's Offer does, and one that only looks.</summary>
    private sealed class AskingTools
    {
        /// <summary>How many asks ran.</summary>
        internal int Asked;

        /// <summary>Asks; refused when told to be.</summary>
        [EndsTurn]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Ask(bool refuse)
        {
            Asked++;
            return refuse ? "Error: not offered." : "Offered: 3 choices.";
        }

        /// <summary>Looks something up, and ends nothing.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Look() => "Found it.";
    }

    /// <summary>A model that calls Ask, and would run on to another stop if asked again.</summary>
    private static FakeChatClient Asks(bool refuse) => new(
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new TextContent("Here is the stop."),
            new FunctionCallContent("call_1", nameof(AskingTools.Ask),
                new Dictionary<string, object?> { ["refuse"] = refuse })
        ])),
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "And on to the next stop.")));

    /// <summary>An engine on the model given, with these tools.</summary>
    private static AgentEngine Engine(IChatClient client, AskingTools tools) => AgentEngine
        .CreateBuilder(new CompositeSkillProvider(), client, TestPaths.Agent(), new EngineLimits())
        .WithToolsets([tools]).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>A turn of an engine with the asking tools; all its text.</summary>
    private static async Task<string> TurnAsync(IChatClient client, AskingTools? tools = null)
    {
        var engine = Engine(client, tools ?? new AskingTools());
        var text = new System.Text.StringBuilder();
        await foreach (var update in engine.StreamPromptAsync(engine.StartConversation(), "Walk me through"))
            text.Append(update.Text);
        return text.ToString();
    }

    /// <summary>Once it has asked, the turn ends: the model isn't asked again, so it can't run on.</summary>
    [Test]
    public async Task ATurnEndsOnceTheVisitorIsAsked()
    {
        var client = Asks(refuse: false);

        string text = await TurnAsync(client);

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(1));
            Assert.That(text, Does.Not.Contain("next stop"));
        });
    }

    /// <summary>A refused ask doesn't end the turn: the model reads why and tries again.</summary>
    [Test]
    public async Task ARefusedAsk_LetsTheModelTryAgain()
    {
        var client = Asks(refuse: true);

        await TurnAsync(client);

        Assert.That(client.Requests, Has.Count.EqualTo(2));
    }

    /// <summary>
    /// An ask carries its own words, so one with no text before it runs and ends the turn: a reply that only
    /// thought first, as a model's progress update before a tool call is, is a whole answer.
    /// </summary>
    [Test]
    public async Task AnAskWithOnlyThinkingBeforeIt_Runs_AndEndsTheTurn()
    {
        var tools = new AskingTools();
        var client = new FakeChatClient(_ => Reply([new TextReasoningContent("I'll offer."), AskCall("call_1")]),
            _ => Reply([new TextContent("next stop")]));

        string text = await TurnAsync(client, tools);

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(1));
            Assert.That(tools.Asked, Is.EqualTo(1));
            Assert.That(text, Does.Not.Contain("next stop"));
        });
    }

    /// <summary>A model reply holding these contents.</summary>
    private static ChatResponse Reply(IList<AIContent> contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A call to Ask that isn't refused.</summary>
    private static FunctionCallContent AskCall(string id) =>
        new(id, nameof(AskingTools.Ask), new Dictionary<string, object?> { ["refuse"] = false });
}
