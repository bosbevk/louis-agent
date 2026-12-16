using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Tests.Delegation;
using static LouisAgent.Core.Tests.Delegation.FakePeer;

namespace LouisAgent.Core.Tests.Agent.Turns;

/// <summary>
/// An identity can have the answer of an agent it asks shown as it is, the way an instance showed a subagent's report
/// (ADR 0079): whole, the line under it left off, the turn ended there. One that doesn't, such as a guide that speaks
/// for itself, keeps the last word.
/// </summary>
public class ShowTheAskedAnswerTests
{
    /// <summary>What the asked agent answers.</summary>
    private const string Answer = "Fixed the null check; 14/14 tests pass.";

    /// <summary>
    /// A model that asks testprod on the host's default pair, and would retype the answer if it were asked again.
    /// </summary>
    private static FakeChatClient Asks() => new(
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new TextContent("Asking testprod."),
            new FunctionCallContent("call_1", nameof(AskAgentTools.AskAgent),
                new Dictionary<string, object?>
                {
                    ["address"] = "testprod",
                    ["message"] = "Do the task.",
                    ["model"] = TestPairs.Model,
                    ["effort"] = TestPairs.Effort
                })
        ])),
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Retyped: " + Answer)));

    /// <summary>The agent that asks, which shows the answer whole or keeps the last word.</summary>
    private static FakeIdentity Asker(bool relays) =>
        new("asker", calls: ["testprod"], relaysAnswersWhole: relays);

    /// <summary>An engine with the ask tools on a stub peer, for the asker given.</summary>
    private static AgentEngine Engine(IChatClient client, FakeIdentity asker)
    {
        IReadOnlyList<IAgentIdentity> identities = [asker, new FakeIdentity("testprod", voice: "testprod/voice-en")];
        return AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), client, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([
                new AskAgentTools(Peers, identities, "the-key", new DelegationLimits(),
                    http: new HttpClient(Peer()), pairs: TestPairs.Host)
            ]).WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>A turn of the engine, as the asker given; all its text.</summary>
    private static async Task<string> TurnAsync(IChatClient client, bool relays)
    {
        var asker = Asker(relays);
        var engine = Engine(client, asker);

        using var _ = TurnIdentity.Use(TurnIdentity.Of(asker));
        var text = new System.Text.StringBuilder();
        await foreach (var update in engine.StreamPromptAsync(engine.StartConversation(), "Do it"))
            text.Append(update.Text);
        return text.ToString();
    }

    /// <summary>
    /// An asker that relays answers whole shows the answer as the agent wrote it, without the line under it, and its
    /// model isn't asked again.
    /// </summary>
    [Test]
    public async Task AnAskerThatRelays_ShowsTheAnswerWhole_AndItsModelIsNotAskedAgain()
    {
        var client = Asks();

        string text = await TurnAsync(client, relays: true);

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(1), "no request to retype it");
            Assert.That(text, Is.EqualTo("Asking testprod.\n\n" + Answer));
        });
    }

    /// <summary>
    /// A client that leaves as it is shown the report leaves the whole turn in the chat, the report in it once.
    /// </summary>
    [Test]
    public async Task AClientLeavingAtTheReport_LeavesItInTheChatOnce()
    {
        var asker = Asker(relays: true);
        var engine = Engine(Asks(), asker);
        var chat = engine.StartConversation();

        using (TurnIdentity.Use(TurnIdentity.Of(asker)))
            await foreach (var update in engine.StreamPromptAsync(chat, "Do it"))
                if (update.Text.Contains(Answer))
                    break;

        Assert.Multiple(() =>
        {
            Assert.That(chat.Messages.Skip(1).Select(message => message.Role),
                Is.EqualTo(new[] { ChatRole.User, ChatRole.Assistant, ChatRole.Tool, ChatRole.Assistant }));
            Assert.That(chat.Messages[^1].Text, Is.EqualTo("\n\n" + Answer));
        });
    }

    /// <summary>An asker that doesn't keeps the last word: its model reads the answer and writes its own.</summary>
    [Test]
    public async Task AnAskerThatDoesNot_WritesItsOwnAnswer()
    {
        var client = Asks();

        string text = await TurnAsync(client, relays: false);

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(2));
            Assert.That(text, Does.Contain("Retyped: "));
        });
    }
}
