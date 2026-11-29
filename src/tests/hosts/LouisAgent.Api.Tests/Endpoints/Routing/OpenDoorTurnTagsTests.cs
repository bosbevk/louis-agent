using System.Net;
using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Usage.Records;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Api.Tests.Endpoints.Routing;

/// <summary>
/// A chat's tags for one turn (FX274): a visitor's day tag is worked out for the turn, so a chat the door let in at
/// 23:59 counts toward the new day after midnight; a chat the door didn't let in keeps the tags it opened with.
/// </summary>
public class OpenDoorTurnTagsTests
{
    /// <summary>A door open to the guide, salted, on a clock a minute before midnight, UTC.</summary>
    private static (OpenDoor Door, FakeTimeProvider Clock) Door()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 23, 59, 0, TimeSpan.Zero));
        return (new OpenDoor(new OpenDoorOptions(["guide"], 2, "a-salt"), clock), clock);
    }

    /// <summary>A visitor's chat the door let in at 23:59 counts toward the new day's tag at 00:01.</summary>
    [Test]
    public void AVisitorsChat_AcrossMidnight_TakesTheNewDaysTag()
    {
        var (door, clock) = Door();
        var visit = new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse("198.51.100.7") } };
        door.Admit("sess_visitor", visit);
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

    /// <summary>A chat the door didn't let in, the owner's own, keeps the tags it opened with.</summary>
    [Test]
    public void AChatTheDoorDidntLetIn_KeepsItsTags()
    {
        var (door, _) = Door();
        var opened = new UsageTags("fix:1", "run-1", null);

        Assert.That(door.TagsForTurn("sess_owner", opened), Is.EqualTo(opened));
    }
}
