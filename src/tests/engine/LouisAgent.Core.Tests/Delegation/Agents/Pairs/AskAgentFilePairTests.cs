using System.Text.Json;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Tests.Delegation.Sequences;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Tests.Delegation.Agents.Pairs;

/// <summary>
/// An agent's file may name the model and effort it runs on, and an ask that names none runs it there; a pair the ask
/// names beats the file's. With neither, an ask of an agent here is refused. In a visitor's chat the file's pair is
/// set aside, a partner's agent gets only what the ask names, and a kept agent carries on on the pair it opened on.
/// </summary>
public class AskAgentFilePairTests
{
    /// <summary>The host's pairs as every refusal that lists them writes them.</summary>
    private const string HostPairs = "haiku at low (default), qwen at off";

    /// <summary>
    /// The asker, who may ask testprod, whose voice names no pair, afprod, whose voice names <c>haiku at low</c>, the
    /// researcher, whose file names <c>qwen at off</c>, the partner's bakery, and a subagent of testprod there is
    /// none of.
    /// </summary>
    private static readonly FakeIdentity Guide = new("guide", voice: "testprod/voice-en",
        calls: ["testprod", "afprod", "testprod.researcher", "partner:bakery", "testprod.typo"]);

    /// <summary>The identities this instance runs.</summary>
    private static readonly IReadOnlyList<IAgentIdentity> Identities =
    [
        Guide, new FakeIdentity("testprod", voice: "testprod/voice-en"),
        new FakeIdentity("afprod", voice: "testprod/voice-af")
    ];

    /// <summary>The tool on this instance and the partner's server, on the host's pairs.</summary>
    private static AskAgentTools Tools(SequencePeer peer) =>
        new(SequencePeer.Servers, Identities, "own-key", new DelegationLimits(), http: new HttpClient(peer.Handler),
            pairs: TestPairs.Host);

    /// <summary>
    /// Asks as the guide, naming the pair given or none, in a visitor's turn, which the host always holds to the
    /// default, or a turn held to the default, when the test says.
    /// </summary>
    private static async Task<string> AskAsync(SequencePeer peer, string address, string? model = null,
        string? effort = null, bool visitor = false, bool held = false)
    {
        using var _ = TurnIdentity.Use(TurnIdentity.Of(Guide) with
        {
            IsVisitor = visitor,
            HeldToTheDefault = visitor || held
        });
        return await Tools(peer).AskAgent(address, "Is a dog allowed?", model, effort);
    }

    /// <summary>Each opening's pair as people say it, " at " for one that names none, in order.</summary>
    private static IReadOnlyList<string> OpenedOn(SequencePeer peer) =>
        Openings(peer).Select(opening => $"{Word(opening, "model")} at {Word(opening, "effort")}").ToList();

    /// <summary>Every opening this instance or the partner was sent, in order.</summary>
    private static IEnumerable<JsonElement> Openings(SequencePeer peer) => peer.Handler.Requests
        .Where(request => request.Method == HttpMethod.Post && new Uri(request.Url).AbsolutePath == "/v1/sessions")
        .Select(request => JsonDocument.Parse(request.Body!).RootElement);

    /// <summary>One word of an opening, nothing when it is left out or null.</summary>
    private static string Word(JsonElement opening, string name) =>
        opening.TryGetProperty(name, out var word) && word.ValueKind == JsonValueKind.String ? word.GetString()! : "";

    /// <summary>
    /// An agent whose file names no pair, asked with none, is refused, saying its file names none and listing the
    /// host's pairs, and nothing is opened.
    /// </summary>
    [Test]
    public async Task AnAgentWhoseFileNamesNoPair_AskedWithNone_IsRefused_SayingSo()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(peer, "testprod");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("'testprod'")
                .And.Contain("names no model and effort").And.Contain(HostPairs));
            Assert.That(peer.Opened, Is.Empty);
        });
    }

    /// <summary>
    /// An address that reaches no agent here, asked with no pair, gets the address's own refusal, naming the roles
    /// there are, not the pair's, and nothing is opened.
    /// </summary>
    [Test]
    public async Task AnAddressThatReachesNoAgent_AskedWithNoPair_GetsTheAddresssRefusal()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(peer, "testprod.typo");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error: testprod has no role 'typo'"));
            Assert.That(peer.Opened, Is.Empty);
        });
    }

    /// <summary>A subagent asked with no pair opens on the pair its file names.</summary>
    [Test]
    public async Task ASubagent_AskedWithNoPair_OpensOnItsFilesPair()
    {
        var peer = new SequencePeer();

        await AskAsync(peer, "testprod.researcher");

        Assert.That(OpenedOn(peer), Is.EqualTo(new[] { "qwen at off" }));
    }

    /// <summary>
    /// An agent in its own voice asked with no pair opens in that voice, on the pair the voice's file names.
    /// </summary>
    [Test]
    public async Task AnAgentInItsOwnVoice_AskedWithNoPair_OpensOnItsVoicesPair()
    {
        var peer = new SequencePeer();

        await AskAsync(peer, "afprod");

        Assert.Multiple(() =>
        {
            Assert.That(OpenedOn(peer), Is.EqualTo(new[] { "haiku at low" }));
            Assert.That(Openings(peer).Single().GetProperty("role").GetString(), Is.EqualTo("testprod/voice-af"));
        });
    }

    /// <summary>A pair the ask names beats the one the agent's file names.</summary>
    [Test]
    public async Task APairTheAskNames_BeatsTheFiles()
    {
        var peer = new SequencePeer();

        await AskAsync(peer, "testprod.researcher", TestPairs.Model, TestPairs.Effort);

        Assert.That(OpenedOn(peer), Is.EqualTo(new[] { "haiku at low" }));
    }

    /// <summary>
    /// In a visitor's chat the file's pair is set aside: the agent opens naming none, so the asked host's default runs.
    /// </summary>
    [Test]
    public async Task InAVisitorsChat_TheFilesPair_IsSetAside()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(peer, "testprod.researcher", visitor: true);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.Not.StartWith("Error"));
            Assert.That(OpenedOn(peer), Is.EqualTo(new[] { " at " }));
        });
    }

    /// <summary>
    /// In a signed-in person's chat, held to the default, the file's pair isn't set aside: one off the default is
    /// refused, listing the host's pairs, and nothing is opened.
    /// </summary>
    [Test]
    public async Task InAPersonsHeldChat_AFilesPairOffTheDefault_IsRefused()
    {
        var peer = new SequencePeer();

        string answer = await AskAsync(peer, "testprod.researcher", held: true);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error: in this chat other agents are asked only on this server's")
                .And.Contain("'qwen at off' can't be used").And.Contain(HostPairs));
            Assert.That(peer.Opened, Is.Empty);
        });
    }

    /// <summary>A partner's agent gets only the pair the ask names, and none when it names none.</summary>
    [Test]
    public async Task APartnersAgent_GetsThePairAsked_OrNone()
    {
        var peer = new SequencePeer();

        await AskAsync(peer, "partner:bakery");
        await AskAsync(peer, "partner:bakery", "qwen", "off");

        Assert.That(OpenedOn(peer), Is.EqualTo(new[] { " at ", "qwen at off" }));
    }

    /// <summary>
    /// A kept agent asked again with no pair carries on its conversation, which keeps the pair it was opened on.
    /// </summary>
    [Test]
    public async Task AKeptAgent_AskedAgainWithNoPair_CarriesOnOnItsOwn()
    {
        var peer = new SequencePeer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(peer, chat, "testprod", ("qwen", "off"), (null, null));

        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.None.StartsWith("Error"));
            Assert.That(peer.Sent, Has.Count.EqualTo(2));
            Assert.That(OpenedOn(peer), Is.EqualTo(new[] { "qwen at off" }));
            Assert.That(chat.Open.Single().Pair?.Text, Is.EqualTo("qwen at off"));
        });
    }

    /// <summary>
    /// A kept agent opened on its file's pair keeps that pair, so an ask naming another is refused, naming it.
    /// </summary>
    [Test]
    public async Task AKeptAgent_OpenedOnItsFilesPair_KeepsIt()
    {
        var peer = new SequencePeer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(peer, chat, "testprod.researcher", (null, null),
            (TestPairs.Model, TestPairs.Effort));

        Assert.Multiple(() =>
        {
            Assert.That(chat.Open.Single().Pair?.Text, Is.EqualTo("qwen at off"));
            Assert.That(answers[1], Does.StartWith("Error").And.Contain("'qwen at off'"));
            Assert.That(peer.Sent, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// In a visitor's chat a kept agent whose file names another pair is never asked on it: it opens naming none,
    /// carries on with none, and an ask naming its file's pair is refused, sending nothing.
    /// </summary>
    [Test]
    public async Task InAVisitorsChat_AKeptAgent_IsNeverAskedOffTheDefault()
    {
        var peer = new SequencePeer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(peer, chat, "testprod.researcher", true, (null, null), ("qwen", "off"),
            (null, null));

        Assert.Multiple(() =>
        {
            Assert.That(OpenedOn(peer), Is.EqualTo(new[] { " at " }));
            Assert.That(chat.Open.Single().Pair, Is.Null);
            Assert.That(answers[1], Does.StartWith("Error").And.Contain("qwen at off"));
            Assert.That(peer.Sent, Has.Count.EqualTo(2), "the first ask and the third, never the refused one");
        });
    }

    /// <summary>
    /// A partner's agent kept on its server's default, asked again on a named pair, is refused, saying it runs on its
    /// server's default, and nothing is sent.
    /// </summary>
    [Test]
    public async Task AKeptPartnersAgent_OnItsServersDefault_AskedOnAPair_IsRefused()
    {
        var peer = new SequencePeer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(peer, chat, "partner:bakery", (null, null), ("qwen", "off"));

        Assert.Multiple(() =>
        {
            Assert.That(answers[1], Does.StartWith("Error").And.Contain("its server's default"));
            Assert.That(peer.Sent, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// An agent here kept on the default in a visitor's chat, asked again naming the default pair, carries on.
    /// </summary>
    [Test]
    public async Task AKeptAgentHere_OnTheDefault_AskedOnTheDefaultPair_CarriesOn()
    {
        var peer = new SequencePeer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChatAsync(peer, chat, "testprod.researcher", true, (null, null),
            (TestPairs.Model, TestPairs.Effort));

        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.None.StartsWith("Error"));
            Assert.That(peer.Sent, Has.Count.EqualTo(2));
        });
    }

    /// <summary>Asks one address as the guide once for each pair given, in one chat and one turn.</summary>
    private static Task<List<string>> AskInOneChatAsync(SequencePeer peer, SubSessionRegistry chat,
        string address, params (string? Model, string? Effort)[] pairs) =>
        AskInOneChatAsync(peer, chat, address, false, pairs);

    /// <summary>
    /// Asks one address as the guide once for each pair given, in one chat and one turn, a visitor's when the test
    /// says.
    /// </summary>
    private static async Task<List<string>> AskInOneChatAsync(SequencePeer peer, SubSessionRegistry chat,
        string address, bool visitor, params (string? Model, string? Effort)[] pairs)
    {
        var tools = Tools(peer);
        var answers = new List<string>();
        using var _ = SubSessionRegistry.Use(chat);
        using var turn = UsageScope.Begin(session: "sess_guide", turn: 1);
        using var who = TurnIdentity.Use(TurnIdentity.Of(Guide) with
        {
            IsVisitor = visitor,
            HeldToTheDefault = visitor
        });
        foreach (var (model, effort) in pairs)
            answers.Add(await tools.AskAgent(address, "Is a dog allowed?", model, effort));
        return answers;
    }
}
