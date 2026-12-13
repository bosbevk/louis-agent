using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Logging;

namespace LouisAgent.Api.Tests.Sessions.Store;

/// <summary>
/// A stored chat comes back only for a caller it answers to, and only on a pair it may still run on: a stranger's ask
/// opens nothing and logs nothing, and a visitor's or a person's chat stored off the host's default answers as gone,
/// while a chat only the key reaches keeps its stored pair.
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

    private static readonly ModelPair OnQwen = new("qwen", ThinkingEffort.Off);

    private static readonly ModelPair OnGpt = new("gpt", ThinkingEffort.Low);

    /// <summary>A stranger's ask of a chat whose pair has left the host answers none, and logs no warning.</summary>
    [Test]
    public async Task AStrangersAsk_OfAChatWhosePairIsGone_AnswersNone_AndLogsNothing()
    {
        var sessions = await StoredAsync(OnGpt, ChatOwner.Person("ann"));
        var console = new StringWriter();

        var got = await WhileReadingTheConsoleAsync(console,
            () => sessions.GetAsync(Id, new SessionCaller(false, "bob")));

        Assert.That(got, Is.Null);
        Assert.That(console.ToString(), Does.Not.Contain(GoneOnGpt));
    }

    /// <summary>A stranger's ask of a chat that would open answers none, and leaves nothing opened in memory.</summary>
    [Test]
    public async Task AStrangersAsk_OfAChatThatWouldOpen_OpensNothing()
    {
        var sessions = await StoredAsync(null, ChatOwner.Person("ann"));

        var got = await sessions.GetAsync(Id, new SessionCaller(false, "bob"));

        Assert.That((got, sessions.Get(Id)), Is.EqualTo(((AgentSession?)null, (AgentSession?)null)));
    }

    /// <summary>
    /// A visitor's chat stored on a pair the host still lists but no longer runs as its default answers the visitor
    /// as gone, and logs why.
    /// </summary>
    [Test]
    public async Task AVisitorsChat_StoredOffTheDefault_AnswersAsGone_AndLogsWhy()
    {
        var sessions = await StoredAsync(OnQwen, ChatOwner.Visitor(out string secret));
        var console = new StringWriter();

        var got = await WhileReadingTheConsoleAsync(console,
            () => sessions.GetAsync(Id, new SessionCaller(false, Secret: secret)));

        Assert.That(got, Is.Null);
        Assert.That(console.ToString(), Does.Contain(GoneOnQwen));
    }

    /// <summary>A chat only the key reaches, stored on a pair the host still lists, comes back on that pair.</summary>
    [Test]
    public async Task AKeyOnlyChat_StoredOffTheDefault_ComesBackOnItsPair()
    {
        var sessions = await StoredAsync(OnQwen, ChatOwner.KeyOnly);

        var got = await sessions.GetAsync(Id, SessionCaller.Operator);

        Assert.That(got?.Pair, Is.EqualTo(OnQwen));
    }

    /// <summary>
    /// Sessions on a host running haiku at low with qwen at off beside it, over a store holding one chat opened on
    /// this pair for this owner.
    /// </summary>
    private static async Task<AgentSessions> StoredAsync(ModelPair? pair, ChatOwner owner)
    {
        var store = new InMemorySessionStore();
        var opening = new SessionRequest([TestToolset.Files.Wire()], Pair: pair, Owner: owner);
        await store.SaveOpeningAsync(new StoredSession(Id, opening, DateTimeOffset.UtcNow, "You help."));
        return AgentSessionsTests.Sessions(store: store, models: TestModels.HaikuAndQwen());
    }

    /// <summary>
    /// Does the work with the console's lines written to this writer, as a fresh logging setup reads it.
    /// </summary>
    private static async Task<T> WhileReadingTheConsoleAsync<T>(StringWriter console, Func<Task<T>> work)
    {
        var original = Console.Error;
        Console.SetError(console);
        try
        {
            AgentLogging.Configure(null);
            return await work();
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
        }
    }
}
