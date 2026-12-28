using System.Security.Claims;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Store;
using Microsoft.AspNetCore.Http;

namespace LouisAgent.Api.Tests.Sessions.Owners;

/// <summary>
/// The sessions find a chat only for a caller it answers to, so a route that looks one up can't forget to ask; a
/// stranger finds nothing, as for a chat that never was.
/// </summary>
public class ChatLookupTests
{
    private static readonly SessionCaller Ann = new(false, "ann");
    private static readonly SessionCaller Bob = new(false, "bob");

    /// <summary>A person's chat is found for them and for the key, and not for another person.</summary>
    [Test]
    public async Task AChat_IsFoundOnlyForACallerItAnswersTo()
    {
        var sessions = AgentSessionsTests.Sessions();
        var chat = await sessions.CreateAsync(new SessionRequest(Owner: ChatOwner.Person("ann")));

        Assert.Multiple(async () =>
        {
            Assert.That((await sessions.GetAsync(chat.Id, Ann)).Session, Is.SameAs(chat));
            Assert.That((await sessions.GetAsync(chat.Id, SessionCaller.Operator)).Session, Is.SameAs(chat));
            Assert.That(await sessions.GetAsync(chat.Id, Bob), Is.EqualTo(FoundSession.None));
        });
    }

    /// <summary>A stranger can't end a chat: it is as if there were none, and the chat stays its owner's.</summary>
    [Test]
    public async Task AStrangersRemove_LeavesTheChat()
    {
        var sessions = AgentSessionsTests.Sessions();
        var chat = await sessions.CreateAsync(new SessionRequest(Owner: ChatOwner.Person("ann")));

        bool removed = await sessions.RemoveAsync(chat.Id, Bob);

        Assert.Multiple(async () =>
        {
            Assert.That(removed, Is.False);
            Assert.That((await sessions.GetAsync(chat.Id, Ann)).Session, Is.SameAs(chat));
        });
    }

    /// <summary>A chat read back from the store after a restart still answers only to its owner.</summary>
    [Test]
    public async Task TheOwner_SurvivesARestart()
    {
        var store = new InMemorySessionStore();
        var chat = await AgentSessionsTests.Sessions(store: store)
            .CreateAsync(new SessionRequest(Owner: ChatOwner.Visitor(out string secret)));
        var restarted = AgentSessionsTests.Sessions(store: store);

        var guessed = await restarted.GetAsync(chat.Id, new SessionCaller(false, Secret: "guess"));
        var owners = await restarted.GetAsync(chat.Id, new SessionCaller(false, Secret: secret));

        Assert.Multiple(() =>
        {
            Assert.That(guessed, Is.EqualTo(FoundSession.None));
            Assert.That(owners.Session?.Id, Is.EqualTo(chat.Id));
        });
    }

    /// <summary>
    /// A request's caller is what it brought: the key the gate saw, the person the gate took, the chat's secret in its
    /// header.
    /// </summary>
    [Test]
    public void ACaller_IsWhatTheRequestBrought()
    {
        var keyed = new DefaultHttpContext();
        AgentKeyGate.MarkKeyed(keyed);
        var person = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ann")], "cookie"))
        };
        AgentKeyGate.MarkSignedIn(person, scope: null);
        var visitor = new DefaultHttpContext();
        visitor.Request.Headers[ApiHeaders.ChatSecret] = "s3cret";

        Assert.Multiple(() =>
        {
            Assert.That(SessionCaller.Of(keyed), Is.EqualTo(SessionCaller.Operator));
            Assert.That(SessionCaller.Of(person), Is.EqualTo(new SessionCaller(false, "ann")));
            Assert.That(SessionCaller.Of(visitor), Is.EqualTo(new SessionCaller(false, Secret: "s3cret")));
        });
    }
}
