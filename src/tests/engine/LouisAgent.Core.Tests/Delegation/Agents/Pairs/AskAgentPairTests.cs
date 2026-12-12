using System.Text.Json;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Delegation.FakePeer;

namespace LouisAgent.Core.Tests.Delegation.Agents.Pairs;

/// <summary>
/// An ask of an agent names the model and the effort it runs on, the pair the asker's voice gives; a lookup agent
/// takes none. The pair is checked in code before anything is sent, and goes in the child's opening.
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

    /// <summary>Asks as the guide, in its own turn, or a visitor's turn with it when the test says.</summary>
    private static async Task<string> AskAsync(StubHandler handler, string address, string? model, string? effort,
        bool visitor = false)
    {
        var guide = TurnIdentity.Of(Guide) with { IsVisitor = visitor };
        using var _ = TurnIdentity.Use(guide);
        return await Tools(handler).AskAgent(address, "Is a dog allowed?", model, effort);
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
    /// An agent's address with no pair, or only half of one, is refused, listing the host's pairs with the default
    /// marked, and nothing is sent.
    /// </summary>
    [TestCase(null, null)]
    [TestCase("haiku", null)]
    [TestCase(null, "low")]
    [TestCase("haiku", "  ")]
    public async Task AnAgentsAddress_WithNoPairOrHalfOfOne_IsRefused_ListingTheHostsPairs(string? model,
        string? effort)
    {
        var handler = Peer();

        string answer = await AskAsync(handler, "testprod", model, effort);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("'testprod'").And.Contain("model and effort")
                .And.Contain(HostPairs));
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
    /// In a visitor's turn another pair of the host's is refused, listing its pairs with the default marked, and no
    /// request is sent.
    /// </summary>
    [Test]
    public async Task AVisitorsTurn_NamingAnotherPair_SendsNothing()
    {
        var handler = Peer();

        string answer = await AskAsync(handler, "testprod", "qwen", "off", visitor: true);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("visitor").And.Contain(HostPairs));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// What the model reads of <c>AskAgent</c> lists none of the host's pairs, so it doesn't move with the host's
    /// profiles, and it names the effort words.
    /// </summary>
    [Test]
    public void TheDescription_ListsNoPair_AndNamesTheEffortWords()
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.AddPublicMethods(Tools(Peer()));
        var askAgent = registry.Live.OfType<AIFunction>().Single(tool => tool.Name == "AskAgent");
        string read = $"{askAgent.Description}\n{askAgent.JsonSchema}";

        Assert.Multiple(() =>
        {
            Assert.That(read, Does.Not.Contain("haiku").And.Not.Contain("qwen"));
            Assert.That(askAgent.Description, Does.Contain("off, low, medium, high"));
        });
    }
}
