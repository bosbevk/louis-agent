using System.Text.Json;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Delegation.FakePeer;

namespace LouisAgent.Core.Tests.Delegation.Agents.Pairs;

/// <summary>
/// An ask of an agent may name the model and the effort it runs on; a lookup agent takes none. The pair is checked in
/// code before anything is sent, goes in the child's opening, and a kept agent carries on only on the pair it was
/// first asked on.
/// </summary>
public class AskAgentPairTests
{
    /// <summary>The lookup agent the guide may ask, beside testprod's own voice.</summary>
    private const string Lookup = "testprod.lookup";

    /// <summary>The host's pairs as every refusal that lists them writes them.</summary>
    private const string HostPairs = "haiku at low (default), qwen at off";

    /// <summary>The asker, who may ask testprod in its voice and its lookup agent.</summary>
    private static readonly FakeIdentity Guide =
        new("guide", voice: "testprod/voice-en", calls: ["testprod", Lookup]);

    /// <summary>The identities this instance runs.</summary>
    private static readonly IReadOnlyList<IAgentIdentity> Identities =
        [Guide, new FakeIdentity("testprod", voice: "testprod/voice-en")];

    /// <summary>The tools on the stub peer, on the host's pairs.</summary>
    private static AskAgentTools Tools(StubHandler handler) =>
        new(Peers, Identities, "the-key", new DelegationLimits(), http: new HttpClient(handler),
            pairs: TestPairs.Host);

    /// <summary>
    /// Asks as the guide, in its own turn, or with it a visitor's turn, which the host always holds to the default, or
    /// a turn held to the default, when the test says.
    /// </summary>
    private static async Task<string> AskAsync(StubHandler handler, string address, string? model, string? effort,
        bool visitor = false, bool held = false)
    {
        var guide = TurnIdentity.Of(Guide) with
        {
            IsVisitor = visitor,
            HeldToTheDefault = visitor || held
        };
        using var _ = TurnIdentity.Use(guide);
        return await Tools(handler).AskAgent(address, "Is a dog allowed?", model, effort);
    }

    /// <summary>Asks testprod as the guide once for each pair given, in one chat and one turn.</summary>
    private static async Task<List<string>> AskInOneChatAsync(StubHandler handler, SubSessionRegistry chat,
        params (string Model, string Effort)[] pairs)
    {
        var tools = Tools(handler);
        var answers = new List<string>();
        using var _ = SubSessionRegistry.Use(chat);
        using var turn = UsageScope.Begin(session: "sess_guide", turn: 1);
        using var who = TurnIdentity.Use(TurnIdentity.Of(Guide));
        foreach (var (model, effort) in pairs)
            answers.Add(await tools.AskAgent("testprod", "Is a dog allowed?", model, effort));
        return answers;
    }

    /// <summary>The model and effort the child's opening was sent, each none when it carries none.</summary>
    private static (string? Model, string? Effort) SentPair(StubHandler handler)
    {
        var opening = JsonDocument.Parse(handler.Requests[0].Body!).RootElement;
        return (Word(opening, "model"), Word(opening, "effort"));
    }

    /// <summary>One word of the opening, none when it is left out or null.</summary>
    private static string? Word(JsonElement opening, string name) =>
        opening.TryGetProperty(name, out var word) && word.ValueKind == JsonValueKind.String ? word.GetString() : null;

    /// <summary>
    /// An agent's address with only half a pair is refused, asking for both or neither and listing the host's pairs
    /// with the default marked, and nothing is sent, even to an agent whose file names a pair.
    /// </summary>
    [TestCase("testprod", "haiku", null)]
    [TestCase("testprod", null, "low")]
    [TestCase("testprod", "haiku", "  ")]
    [TestCase("testprod.researcher", "haiku", null)]
    public async Task AnAgentsAddress_WithHalfAPair_IsRefused_ListingTheHostsPairs(string address, string? model,
        string? effort)
    {
        var handler = Peer();

        string answer = await AskAsync(handler, address, model, effort);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain($"'{address}'")
                .And.Contain("both model and effort, or neither").And.Contain(HostPairs));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>A lookup agent's address given either word is refused, naming the address and no pair.</summary>
    [TestCase("haiku", null)]
    [TestCase(null, "low")]
    [TestCase("haiku", "low")]
    public async Task ALookupAgentsAddress_GivenAPair_IsRefused(string? model, string? effort)
    {
        var handler = Peer();

        string answer = await AskAsync(handler, Lookup, model, effort);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain($"'{Lookup}' is a lookup agent")
                .And.Contain("without model and effort").And.Not.Contain("haiku at low"));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>An effort that isn't one is refused, naming the effort words.</summary>
    [Test]
    public async Task AnUnknownEffort_IsRefused_NamingTheEffortWords()
    {
        var handler = Peer();

        string answer = await AskAsync(handler, "testprod", "haiku", "max");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("'max'").And.Contain("off, low, medium, high"));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A pair this host lacks is refused for an agent here, listing the host's pairs, and nothing is sent.
    /// </summary>
    [Test]
    public async Task APairThisHostLacks_IsRefusedForAnAgentHere_ListingItsPairs()
    {
        var handler = Peer();

        string answer = await AskAsync(handler, "testprod", "sonnet", "low");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("'sonnet at low'").And.Contain(HostPairs));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>The pair named reaches the child's opening, whichever of the host's pairs it is.</summary>
    [TestCase("haiku", "low")]
    [TestCase("qwen", "off")]
    public async Task ThePairNamed_ReachesTheChildsOpening(string model, string effort)
    {
        var handler = Peer();

        await AskAsync(handler, "testprod", model, effort);

        Assert.That(SentPair(handler), Is.EqualTo((model, effort)));
    }

    /// <summary>In a visitor's turn the host's default pair goes out as any ask's does.</summary>
    [Test]
    public async Task AVisitorsTurn_NamingTheDefault_GoesOut()
    {
        var handler = Peer();

        await AskAsync(handler, "testprod", TestPairs.Model, TestPairs.Effort, visitor: true);

        Assert.That(SentPair(handler), Is.EqualTo((TestPairs.Model, TestPairs.Effort)));
    }

    /// <summary>
    /// In a turn held to the default, a visitor's or a signed-in person's, another pair of the host's is refused,
    /// listing its pairs with the default marked, and no request is sent.
    /// </summary>
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task AHeldTurn_NamingAnotherPair_SendsNothing(bool visitor, bool held)
    {
        var handler = Peer();

        string answer = await AskAsync(handler, "testprod", "qwen", "off", visitor, held);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error: in this chat other agents are asked only on this server's")
                .And.Contain("'qwen at off' can't be used").And.Contain(HostPairs));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A turn held to the default opens the agent it asks held too, so the host that answers keeps it there; a turn
    /// that isn't held sends no mark.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AHeldTurn_OpensTheAgentHeld(bool held)
    {
        var handler = Peer();

        await AskAsync(handler, "testprod", TestPairs.Model, TestPairs.Effort, held: held);

        var opening = JsonDocument.Parse(handler.Requests[0].Body!).RootElement;
        bool sentHeld = opening.TryGetProperty("default_pair_only", out var mark) && mark.GetBoolean();
        Assert.That(sentHeld, Is.EqualTo(held));
    }

    /// <summary>
    /// A kept agent asked again on another pair is refused, naming the pair its conversation runs on and no other;
    /// nothing is sent to it, and the chat still keeps it.
    /// </summary>
    [Test]
    public async Task AKeptAgent_AskedOnAnotherPair_IsRefused_NamingItsOwn()
    {
        var handler = Peer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(handler, chat, (TestPairs.Model, TestPairs.Effort), ("qwen", "off"));

        Assert.Multiple(() =>
        {
            Assert.That(answers[1], Does.StartWith("Error").And.Contain("'testprod'").And.Contain("'haiku at low'")
                .And.Not.Contain("qwen"));
            Assert.That(Calls(handler).Count(call => call.EndsWith("/messages")), Is.EqualTo(1));
            Assert.That(Calls(handler), Has.None.StartsWith("DELETE"));
            Assert.That(chat.Open, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A kept agent's refusal for another pair costs the turn none of its asks and sends nothing, not even a read of
    /// its work: with two asks a turn, both still go out after it.
    /// </summary>
    [Test]
    public async Task AKeptAgent_AskedOnAnotherPair_TakesNoneOfTheTurnsAsks_AndSendsNothing()
    {
        var handler = Peer();
        var chat = new SubSessionRegistry(new DelegationLimits());
        var tools = new AskAgentTools(Peers, Identities, "the-key", new DelegationLimits { AsksPerTurn = 2 },
            http: new HttpClient(handler), pairs: TestPairs.Host);
        using var _ = SubSessionRegistry.Use(chat);
        using var who = TurnIdentity.Use(TurnIdentity.Of(Guide));
        using (UsageScope.Begin(session: "sess_guide", turn: 1))
            await tools.AskAgent("testprod", "Is a dog allowed?", TestPairs.Model, TestPairs.Effort);

        // The next turn asks on another pair first, then twice on the kept agent's own.
        using var nextTurn = UsageScope.Begin(session: "sess_guide", turn: 2);
        int sentBefore = handler.Requests.Count;
        string refused = await tools.AskAgent("testprod", "Is a cat allowed?", "qwen", "off");
        int sentWith = handler.Requests.Count - sentBefore;
        string[] after =
        [
            await tools.AskAgent("testprod", "And a bird?", TestPairs.Model, TestPairs.Effort),
            await tools.AskAgent("testprod", "And a fish?", TestPairs.Model, TestPairs.Effort)
        ];

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.StartWith("Error: this chat's conversation with 'testprod'"));
            Assert.That(sentWith, Is.Zero);
            Assert.That(after, Has.None.StartsWith("Error"));
        });
    }

    /// <summary>A kept agent asked again on its own pair carries on its conversation, which keeps that pair.</summary>
    [Test]
    public async Task AKeptAgent_AskedOnItsOwnPair_CarriesOn()
    {
        var handler = Peer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(handler, chat, ("qwen", "off"), ("qwen", "off"));

        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.None.StartsWith("Error"));
            Assert.That(Calls(handler).Where(call => call.EndsWith("/messages")),
                Is.EqualTo(new[] { "POST /v1/sessions/sess_child/messages", "POST /v1/sessions/sess_child/messages" }));
            Assert.That(chat.Open.Single().Pair?.Text, Is.EqualTo("qwen at off"));
        });
    }

    /// <summary>
    /// What the model reads of <c>AskAgent</c> lists none of the host's pairs, so it doesn't move with the host's
    /// profiles, names the effort words, and says a pair is named only to run the agent on another than its file's.
    /// </summary>
    [Test]
    public void TheDescription_ListsNoPair_AndSaysAPairIsNamedOnlyToRunOnAnother()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.AddPublicMethods(Tools(Peer()));
        var askAgent = registry.Live.OfType<AIFunction>().Single(tool => tool.Name == "AskAgent");
        string read = $"{askAgent.Description}\n{askAgent.JsonSchema}";

        Assert.Multiple(() =>
        {
            Assert.That(read, Does.Not.Contain("haiku").And.Not.Contain("qwen"));
            Assert.That(askAgent.Description, Does.Contain("off, low, medium, high")
                .And.Contain("runs on the model and effort its own file names")
                .And.Contain("only to run it on another pair"));
            Assert.That($"{askAgent.JsonSchema}", Does.Contain("only to run the agent on another pair than its file"));
        });
    }
}
