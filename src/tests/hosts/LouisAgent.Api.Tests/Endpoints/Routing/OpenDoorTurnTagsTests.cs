using System.Net;
using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Visitors;
using LouisAgent.Core.Usage.Records;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Api.Tests.Endpoints.Routing;

/// <summary>
/// A chat's tags for one turn: a visitor's day tag is worked out for the turn, so a chat the door let in at
/// 23:59 counts toward the new day after midnight; a chat the door didn't let in keeps the tags it opened with.
/// </summary>
public class OpenDoorTurnTagsTests
{
    /// <summary>The door's settings: open to the guide, twice a day, its visitors' day tags salted.</summary>
    private static OpenDoorOptions GuideDoor() => new()
    {
        Identities = ["guide"],
        SessionsPerDay = 2,
        VisitorSalt = "a-salt"
    };

    /// <summary>A door open to the guide, salted, on a clock a minute before midnight, UTC.</summary>
    private static (OpenDoor Door, FakeTimeProvider Clock) Door()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 23, 59, 0, TimeSpan.Zero));
        return (new OpenDoor(GuideDoor(), clock), clock);
    }

    /// <summary>A visitor's chat the door let in at 23:59 counts toward the new day's tag at 00:01.</summary>
    [Test]
    public void AVisitorsChat_AcrossMidnight_TakesTheNewDaysTag()
    {
        var (door, clock) = Door();
        door.Admit("sess_visitor", Visit("198.51.100.7"));
        string? yesterday = door.VisitorTagOfSession("sess_visitor");
        var opened = new UsageTags(null, null, OpenDoor.LedgerService, Visitor: yesterday);

        clock.Advance(TimeSpan.FromMinutes(2));
        var turn = door.TagsForTurn("sess_visitor", opened);

        Assert.Multiple(() =>
        {
            Assert.That(turn.Visitor, Is.Not.Null.And.Not.EqualTo(yesterday));
            Assert.That(turn.Visitor, Is.EqualTo(door.VisitorTagOfSession("sess_visitor")));
            Assert.That(turn with { Visitor = yesterday }, Is.EqualTo(opened), "only the day's tag moves");
        });
    }

    /// <summary>
    /// A stored visitor's chat, resumed after a restart from another address, keeps the visitor who opened it: the
    /// door lets it in again under the key it was stored with, never the address resuming it.
    /// </summary>
    [Test]
    public async Task AStoredChat_ResumedFromAnotherAddress_KeepsItsVisitor()
    {
        var (before, clock) = Door();
        before.Admit("sess_visitor", Visit("198.51.100.7"));
        string? theirs = before.VisitorTagOfSession("sess_visitor");
        string? key = VisitorTag.KeyOf("a-salt", "198.51.100.7");
        var stored = new SessionHolding(true, "guide", key);
        var after = new OpenDoor(GuideDoor(), clock, _ => Task.FromResult(stored));

        await after.ConsiderAsync(Visit("203.0.113.9", "/v1/sessions/sess_visitor/messages"));

        Assert.That(after.VisitorTagOfSession("sess_visitor"), Is.Not.Null.And.EqualTo(theirs));
    }

    /// <summary>A stored visitor's chat with no key counts as no visitor's once resumed: no tag is made up.</summary>
    [Test]
    public async Task AStoredChatWithNoKey_CountsAsNoVisitors()
    {
        var (_, clock) = Door();
        var stored = new SessionHolding(true, "guide", null);
        var after = new OpenDoor(GuideDoor(), clock, _ => Task.FromResult(stored));

        await after.ConsiderAsync(Visit("203.0.113.9", "/v1/sessions/sess_old/messages"));

        Assert.That(after.VisitorTagOfSession("sess_old"), Is.Null);
    }

    /// <summary>
    /// A stored visitor's chat with no key, re-admitted after a restart, drops the day tag it opened with for the turn
    /// so no stale visitor is counted; its visitors' service tag stays.
    /// </summary>
    [Test]
    public async Task AKeylessVisitorsChat_DropsItsOldTag_KeepingItsService()
    {
        var (_, clock) = Door();
        var stored = new SessionHolding(true, "guide", null);
        var after = new OpenDoor(GuideDoor(), clock, _ => Task.FromResult(stored));
        var opened = new UsageTags(null, null, OpenDoor.LedgerService, Visitor: "an-old-day-tag");

        await after.ConsiderAsync(Visit("203.0.113.9", "/v1/sessions/sess_old/messages"));
        var turn = after.TagsForTurn("sess_old", opened);

        Assert.That(turn, Is.EqualTo(opened with { Visitor = null }));
    }

    /// <summary>
    /// A child a resumed visitor's chat opens counts for the same visitor: it takes its parent's key, never
    /// the key of the address that resumed the parent.
    /// </summary>
    [Test]
    public async Task AChildOfAResumedChat_CountsForTheSameVisitor()
    {
        var (before, clock) = Door();
        before.Admit("sess_visitor", Visit("198.51.100.7"));
        var stored = new SessionHolding(true, "guide", VisitorTag.KeyOf("a-salt", "198.51.100.7"));
        var after = new OpenDoor(GuideDoor(), clock, _ => Task.FromResult(stored));
        await after.ConsiderAsync(Visit("203.0.113.9", "/v1/sessions/sess_visitor/messages"));

        var child = Visit("203.0.113.9");
        child.Request.Method = HttpMethods.Post;
        child.Request.ContentType = "application/json";
        child.Request.Body = new MemoryStream("""{"identity":"guide","parent":"sess_visitor#2"}"""u8.ToArray());
        await after.ConsiderAsync(child);
        after.Admit("sess_child", child);

        Assert.That(after.VisitorTagOfSession("sess_child"),
            Is.Not.Null.And.EqualTo(before.VisitorTagOfSession("sess_visitor")));
    }

    /// <summary>A request from this address, to this path.</summary>
    private static DefaultHttpContext Visit(string address, string path = "/v1/sessions")
    {
        var visit = new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse(address) } };
        visit.Request.Path = path;
        return visit;
    }

    /// <summary>A chat the door didn't let in, the owner's own, keeps the tags it opened with.</summary>
    [Test]
    public void AChatTheDoorDidntLetIn_KeepsItsTags()
    {
        var (door, _) = Door();
        var opened = new UsageTags("fix:1", "run-1", null);

        Assert.That(door.TagsForTurn("sess_owner", opened), Is.EqualTo(opened));
    }
}
