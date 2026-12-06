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
        public string Ask(bool refuse)
        {
            Asked++;
            return refuse ? "Error: not offered." : "Offered: 3 choices.";
        }

        /// <summary>Looks something up, and ends nothing.</summary>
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
        .WithToolsets([tools]).Build();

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
    /// An ask with no words before it in the turn isn't run: the model is told to write its answer first, and the
    /// ask that comes with words ends the turn.
    /// </summary>
    [Test]
    public async Task ABareAsk_IsRefused_UntilTheAnswerHasWords()
    {
        var tools = new AskingTools();
        var client = new FakeChatClient(_ => Reply([AskCall("call_1")]),
            _ => Reply([new TextContent("Words."), AskCall("call_2")]), _ => Reply([new TextContent("next stop")]));

        string text = await TurnAsync(client, tools);

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(2));
            Assert.That(Result(client.Requests[1]), Does.StartWith("Error:").And.Contain("Write your answer"));
            Assert.That(tools.Asked, Is.EqualTo(1), "only the ask that came with words ran");
            Assert.That(text, Does.Contain("Words.").And.Not.Contain("next stop"));
        });
    }

    /// <summary>Words earlier in the same turn, before another tool's call, let a later bare ask run.</summary>
    [Test]
    public async Task WordsEarlierInTheTurn_LetABareAskRun()
    {
        var look = new FunctionCallContent("call_1", nameof(AskingTools.Look), new Dictionary<string, object?>());
        var client = new FakeChatClient(_ => Reply([new TextContent("Let me look."), look]),
            _ => Reply([AskCall("call_2")]), _ => Reply([new TextContent("next stop")]));

        await TurnAsync(client);

        Assert.That(client.Requests, Has.Count.EqualTo(2));
    }

    /// <summary>Thinking isn't words: an ask whose reply only thought is refused.</summary>
    [Test]
    public async Task ThinkingAlone_IsNotWords()
    {
        var client = new FakeChatClient(_ => Reply([new TextReasoningContent("I'll offer."), AskCall("call_1")]),
            _ => Reply([new TextContent("Words."), AskCall("call_2")]));

        await TurnAsync(client);

        Assert.That(Result(client.Requests[1]), Does.StartWith("Error:"));
    }

    /// <summary>Words from the chat's earlier turn don't count for this one: its bare ask is refused.</summary>
    [Test]
    public async Task WordsFromAnEarlierTurn_DontCount()
    {
        var client = new FakeChatClient(_ => Reply([new TextContent("Hello.")]), _ => Reply([AskCall("call_1")]),
            _ => Reply([new TextContent("Words."), AskCall("call_2")]));
        var engine = Engine(client, new AskingTools());
        var chat = engine.StartConversation();

        await foreach (var _ in engine.StreamPromptAsync(chat, "Hi"))
        {
        }

        await foreach (var _ in engine.StreamPromptAsync(chat, "Walk me through"))
        {
        }

        Assert.That(Result(client.Requests[2]), Does.StartWith("Error:"));
    }

    /// <summary>A model reply holding these contents.</summary>
    private static ChatResponse Reply(IList<AIContent> contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A call to Ask that isn't refused.</summary>
    private static FunctionCallContent AskCall(string id) =>
        new(id, nameof(AskingTools.Ask), new Dictionary<string, object?> { ["refuse"] = false });

    /// <summary>The one tool result a request carries back to the model.</summary>
    private static string Result((List<ChatMessage> Messages, ChatOptions? Options) request) =>
        request.Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().Last().Result
            ?.ToString() ?? "";
}
