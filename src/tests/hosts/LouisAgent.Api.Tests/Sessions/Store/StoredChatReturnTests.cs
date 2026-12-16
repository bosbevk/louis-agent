using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Api.Tests.Sessions.Store;

/// <summary>
/// A stored chat comes back only for a caller it answers to, and only on a pair it may still run on: a stranger's ask
/// opens nothing and logs nothing, and a chat held to the default (a visitor's, a person's, or one asked for held)
/// stored off the host's default answers as gone, while a chat only the key reaches and not held keeps its stored
/// pair. A chat that can't open right now is there all the same, and says why in words its caller may read.
/// </summary>
/// <remarks>Not run beside other tests: the warning is read from the console, which every test shares.</remarks>
[NonParallelizable]
public class StoredChatReturnTests
{
    private const string Id = "sess_stored";

    /// <summary>The words the warning of a chat stored on qwen at off starts with.</summary>
    private const string GoneOnQwen = $"Chat {Id} was stored on qwen at off";

    /// <summary>The words the warning of a chat stored on gpt at low starts with.</summary>
    private const string GoneOnGpt = $"Chat {Id} was stored on gpt at low";

    /// <summary>Why a chat on the pack that is off on this host can't open.</summary>
    private const string ToolsetOff =
        $"Toolset '{AgentSessionsTests.OffPack}' needs OFF_PACK_URL to be set on this instance.";

    private static readonly ModelPair OnQwen = new("qwen", ThinkingEffort.Off);

    private static readonly ModelPair OnGpt = new("gpt", ThinkingEffort.Low);

    /// <summary>A stranger's ask of a chat whose pair has left the host answers none, and logs no warning.</summary>
    [Test]
    public async Task AStrangersAsk_OfAChatWhosePairIsGone_AnswersNone_AndLogsNothing()
    {
        var sessions = await StoredAsync(OnGpt, ChatOwner.Person("ann"));

        var (got, lines) =
            await TestConsole.ReadWhileAsync(() => sessions.GetAsync(Id, new SessionCaller(false, "bob")));

        Assert.That(got, Is.EqualTo(FoundSession.None));
        Assert.That(lines, Does.Not.Contain(GoneOnGpt));
    }

    /// <summary>A stranger's ask of a chat that would open answers none, and leaves nothing opened in memory.</summary>
    [Test]
    public async Task AStrangersAsk_OfAChatThatWouldOpen_OpensNothing()
    {
        var sessions = await StoredAsync(null, ChatOwner.Person("ann"));

        var got = await sessions.GetAsync(Id, new SessionCaller(false, "bob"));

        Assert.That((got, sessions.Get(Id)), Is.EqualTo((FoundSession.None, (AgentSession?)null)));
    }

    /// <summary>
    /// A visitor's chat stored on a pair the host still lists but no longer runs as its default answers the visitor
    /// as gone, and logs why.
    /// </summary>
    [Test]
    public async Task AVisitorsChat_StoredOffTheDefault_AnswersAsGone_AndLogsWhy()
    {
        var sessions = await StoredAsync(OnQwen, ChatOwner.Visitor(out string secret));

        var (got, lines) =
            await TestConsole.ReadWhileAsync(() => sessions.GetAsync(Id, new SessionCaller(false, Secret: secret)));

        Assert.That(got, Is.EqualTo(FoundSession.None));
        Assert.That(lines, Does.Contain(GoneOnQwen));
    }

    /// <summary>A chat only the key reaches, stored on a pair the host still lists, comes back on that pair.</summary>
    [Test]
    public async Task AKeyOnlyChat_StoredOffTheDefault_ComesBackOnItsPair()
    {
        var sessions = await StoredAsync(OnQwen, ChatOwner.KeyOnly);

        var got = await sessions.GetAsync(Id, SessionCaller.Operator);

        Assert.That(got.Session?.Pair, Is.EqualTo(OnQwen));
    }

    /// <summary>
    /// A chat only the key reaches but held to the default, asked for held or tagged as the door's, stored on a pair
    /// the host still lists but no longer runs as its default, answers as gone, and logs why.
    /// </summary>
    [TestCase(true, null)]
    [TestCase(false, OpenDoor.LedgerService)]
    public async Task AHeldKeyOnlyChat_StoredOffTheDefault_AnswersAsGone_AndLogsWhy(bool asked, string? service)
    {
        var held = new SessionRequest([TestToolset.Files.Wire()], new UsageTags(null, null, service), Pair: OnQwen,
            Owner: ChatOwner.KeyOnly)
        { DefaultPairOnly = asked };
        var sessions = await StoredAsync(held);

        var (got, lines) = await TestConsole.ReadWhileAsync(() => sessions.GetAsync(Id, SessionCaller.Operator));

        Assert.That(got, Is.EqualTo(FoundSession.None));
        Assert.That(lines, Does.Contain(GoneOnQwen));
    }

    /// <summary>
    /// A person's chat whose toolset is off here tells both the person, signed in, and the key the real reason.
    /// </summary>
    [Test]
    public async Task AChatWhoseToolsetIsOff_TellsItsPersonAndTheKeyTheReason()
    {
        var opening = new SessionRequest([AgentSessionsTests.OffPack], Owner: ChatOwner.Person("ann"));
        var sessions = await StoredAsync(opening);

        var person = await sessions.GetAsync(Id, new SessionCaller(false, "ann"));
        var key = await sessions.GetAsync(Id, SessionCaller.Operator);

        var notNow = new FoundSession(null, ToolsetOff);
        Assert.That((person, key), Is.EqualTo((notNow, notNow)));
    }

    /// <summary>
    /// Sessions on a host running haiku at low with qwen at off beside it, over a store holding one chat opened on
    /// this pair for this owner.
    /// </summary>
    private static Task<AgentSessions> StoredAsync(ModelPair? pair, ChatOwner owner) =>
        StoredAsync(new SessionRequest([TestToolset.Files.Wire()], Pair: pair, Owner: owner));

    /// <summary>
    /// Sessions on a host running haiku at low with qwen at off beside it, over a store holding one chat opened as
    /// this request asks.
    /// </summary>
    private static async Task<AgentSessions> StoredAsync(SessionRequest opening)
    {
        var store = new InMemorySessionStore();
        await store.SaveOpeningAsync(new StoredSession(Id, opening, DateTimeOffset.UtcNow, "You help."));
        return AgentSessionsTests.Sessions(store: store, models: TestModels.HaikuAndQwen());
    }
}
