using System.Text.Json;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Sequences;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Tests.Delegation.Sequences;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Tests.Delegation.Agents.Sequences;

/// <summary>
/// The engine forces a sequence on the ask: asking the first step of one of the asker's sequences runs the whole
/// sequence for one of the turn's asks, a later step is never asked on its own, and an address in no sequence is
/// asked as before.
/// </summary>
public class AskAgentSequenceTests
{
    /// <summary>The steps of the asker's sequence: a voice and a subagent here, then a shop on the partner.</summary>
    private static readonly string[] ThreeSteps = ["testprod", "testprod.researcher", "partner:shop"];

    /// <summary>The asker, which runs the sequence and may also ask the shop's bakery on its own.</summary>
    private static readonly FakeIdentity Triage = new("triage", calls: [.. ThreeSteps, "partner:bakery"],
        sequences: [new AgentSequence("fix-an-error", ThreeSteps)]);

    /// <summary>
    /// An asker whose sequence starts with afprod, whose voice names <c>haiku at low</c>, then the researcher, whose
    /// file names <c>qwen at off</c>, then the partner's shop.
    /// </summary>
    private static readonly FakeIdentity Sorter = Asker("sorter", ["afprod", "testprod.researcher", "partner:shop"]);

    /// <summary>An asker whose sequence reaches testprod, whose voice names no pair, after afprod.</summary>
    private static readonly FakeIdentity Checker = Asker("checker", ["afprod", "testprod"]);

    /// <summary>The identities this instance runs.</summary>
    private static readonly IReadOnlyList<IAgentIdentity> Identities =
    [
        Triage, Sorter, Checker, new FakeIdentity("testprod", voice: "testprod/voice-en"),
        new FakeIdentity("afprod", voice: "testprod/voice-af")
    ];

    /// <summary>An asker that may call each of these steps and runs them as one sequence.</summary>
    private static FakeIdentity Asker(string name, string[] steps) =>
        new(name, calls: steps, sequences: [new AgentSequence("sort-a-report", steps)]);

    /// <summary>The tool on the pretend servers and the host's pairs.</summary>
    private static AskAgentTools Tools(SequencePeer peer) =>
        new(SequencePeer.Servers, Identities, "own-key", new DelegationLimits(), http: new HttpClient(peer.Handler),
            pairs: TestPairs.Host);

    /// <summary>
    /// Asks an address as the asker, on the host's default pair, with the tool's other arguments as given.
    /// </summary>
    private static async Task<string> AskAsync(AskAgentTools tools, string address, string? tool = null,
        bool stronger = false)
    {
        using var _ = TurnIdentity.Use(TurnIdentity.Of(Triage));
        return await tools.AskAgent(address, "The build fails on main.", TestPairs.Model, TestPairs.Effort, tool: tool,
            stronger: stronger);
    }

    /// <summary>
    /// Asking the first step runs the whole sequence in its order, and the answer is the sequence's: the last step's
    /// answer under the line naming every step.
    /// </summary>
    [Test]
    public async Task AskingTheFirstStep_RunsTheWholeSequence()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(Tools(peer), "TestProd");

        Assert.Multiple(() =>
        {
            Assert.That(peer.Opened,
                Is.EqualTo(new[] { "self testprod", "self testprod.researcher", "partner shop" }));
            string last = SequencePeer.Framed("partner:shop", "Answer 3");
            Assert.That(answer, Does.StartWith($"{last}\n\n[Answered by the sequence fix-an-error, in this order: "));
        });
    }

    /// <summary>Every step of the sequence, here and on the partner, opens on the pair the first ask named.</summary>
    [Test]
    public async Task EveryStep_OpensOnTheFirstAsksPair()
    {
        var peer = new SequencePeer();

        using (TurnIdentity.Use(TurnIdentity.Of(Triage)))
            await Tools(peer).AskAgent("testprod", "The build fails on main.", "qwen", "off");

        Assert.That(PairsOpened(peer), Is.EqualTo(new[] { "qwen at off", "qwen at off", "qwen at off" }));
    }

    /// <summary>
    /// With no pair asked, each step here opens on the pair its own file names, and the partner's step on none, so
    /// the partner's own default runs.
    /// </summary>
    [Test]
    public async Task WithNoPairAsked_EachStepOpensOnItsOwnFilesPair()
    {
        var peer = new SequencePeer();

        using (TurnIdentity.Use(TurnIdentity.Of(Sorter)))
            await Tools(peer).AskAgent("afprod", "The build fails on main.");

        Assert.That(PairsOpened(peer), Is.EqualTo(new[] { "haiku at low", "qwen at off", " at " }));
    }

    /// <summary>
    /// In a visitor's turn every step's file pair is set aside: each step, here and on the partner, opens naming no
    /// model and no effort, so the asked host's default runs.
    /// </summary>
    [Test]
    public async Task InAVisitorsTurn_EveryStep_OpensNamingNoPair()
    {
        var peer = new SequencePeer();

        using (TurnIdentity.Use(TurnIdentity.Of(Sorter) with { IsVisitor = true }))
            await Tools(peer).AskAgent("afprod", "The build fails on main.");

        Assert.That(PairsOpened(peer), Is.EqualTo(new[] { " at ", " at ", " at " }));
    }

    /// <summary>
    /// With no pair asked, a step whose file names none is refused when the sequence reaches it, saying so, and
    /// nothing is opened for it.
    /// </summary>
    [Test]
    public async Task WithNoPairAsked_AStepWhoseFileNamesNone_IsRefusedWhenReached()
    {
        var peer = new SequencePeer();

        string answer;
        using (TurnIdentity.Use(TurnIdentity.Of(Checker)))
            answer = await Tools(peer).AskAgent("afprod", "The build fails on main.");

        Assert.Multiple(() =>
        {
            Assert.That(peer.Opened, Is.EqualTo(new[] { "self afprod" }));
            Assert.That(answer, Does.Contain("'testprod'").And.Contain("names no model and effort"));
        });
    }

    /// <summary>The pair each session was opened on, here and on the partner, in order.</summary>
    private static IEnumerable<string> PairsOpened(SequencePeer peer) => peer.Handler.Requests
        .Where(request => request.Method == HttpMethod.Post && new Uri(request.Url).AbsolutePath == "/v1/sessions")
        .Select(request => PairOf(JsonDocument.Parse(request.Body!).RootElement));

    /// <summary>The pair an opening names, as people say it; a word it leaves out reads as nothing.</summary>
    private static string PairOf(JsonElement opening) => $"{Word(opening, "model")} at {Word(opening, "effort")}";

    /// <summary>One word of an opening, nothing when it is left out.</summary>
    private static string Word(JsonElement opening, string name) =>
        opening.TryGetProperty(name, out var word) ? $"{word}" : "";

    /// <summary>
    /// The sequence takes one of the turn's three asks, and its steps take none: two more asks go, a third is
    /// refused.
    /// </summary>
    [Test]
    public async Task ASequence_TakesOneOfTheTurnsAsks_ItsStepsNone()
    {
        var peer = new SequencePeer();
        var tools = Tools(peer);

        var answers = new List<string>();
        using (UsageScope.Begin(session: "sess_triage", turn: 1))
            foreach (string address in new[] { "testprod", "partner:bakery", "partner:bakery", "partner:bakery" })
                answers.Add(await AskAsync(tools, address));

        Assert.Multiple(() =>
        {
            Assert.That(answers.Take(3), Has.None.StartsWith("Error"));
            Assert.That(answers[3], Does.StartWith("Error: this turn has already asked other agents 3 times"));
        });
    }

    /// <summary>
    /// A later step is never asked on its own: the reason names the sequence and the address that starts it, and
    /// nothing is opened.
    /// </summary>
    [Test]
    public async Task ALaterStep_IsRefused_NamingTheAddressThatStartsIt()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(Tools(peer), "testprod.researcher");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo(
                "Error: testprod.researcher is step 2 of the sequence fix-an-error, so it is never asked on its " +
                "own. Ask testprod, which runs the whole sequence in order."));
            Assert.That(peer.Opened, Is.Empty);
        });
    }

    /// <summary>An ask that starts a sequence takes no tool and no stronger model, and runs nothing with one.</summary>
    [TestCase("FetchUrl", false)]
    [TestCase(null, true)]
    public async Task AToolOrAStrongerModel_OnAnAskThatStartsASequence_IsRefused(string? tool, bool stronger)
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(Tools(peer), "testprod", tool, stronger);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo(
                "Error: testprod starts the sequence fix-an-error, which takes neither a tool nor a stronger " +
                "model. Ask it without them."));
            Assert.That(peer.Opened, Is.Empty);
        });
    }

    /// <summary>An address in no sequence is asked as before: one agent, under its own line.</summary>
    [Test]
    public async Task AnAddressInNoSequence_IsAskedAsBefore()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(Tools(peer), "partner:bakery");

        Assert.Multiple(() =>
        {
            Assert.That(peer.Opened, Is.EqualTo(new[] { "partner bakery" }));
            Assert.That(answer, Does.StartWith("<outside-text kind=\"agent-answer\" name=\"partner:bakery\" ")
                .And.Contain("\">\nAnswer 1\n</outside-text").And.Contain("\">\n\n[Answered by partner:bakery"));
        });
    }
}
