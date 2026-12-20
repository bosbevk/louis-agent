using LouisAgent.Core.Mcp.Links;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Mcp.Tests.Links;

/// <summary>
/// One chat's links of one server: each gets the next handle, named for the server and never given twice, and at most
/// the host's number of them is kept, each only for the host's time.
/// </summary>
public class ChatLinksTests
{
    /// <summary>An address a server gave, which the model never reads.</summary>
    private const string Address = "file:///secret/gate.log";

    /// <summary>The kind the server said the link holds.</summary>
    private const string Picture = "image/jpeg";

    /// <summary>How many times two keeps race, each on a new chat's links.</summary>
    private const int Rounds = 50;

    /// <summary>The host's limits at their defaults: 64 links, each for 15 minutes.</summary>
    private static readonly McpServerLimits Limits = new();

    /// <summary>A chat's links of a server named gate, on this clock.</summary>
    private static ChatLinks GateLinks(TimeProvider clock) => new("gate", Limits, clock);

    /// <summary>Keeps this many links one after another, and hands back their handles in order.</summary>
    private static string[] Keep(ChatLinks links, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => links.Keep(Address, Picture).Handle)];

    /// <summary>The handles count up from one, each named for the server that gave the link.</summary>
    [Test]
    public void Handles_CountUpFromOne_NamedForTheServer()
    {
        var links = GateLinks(new FakeTimeProvider());

        Assert.That(Keep(links, 3), Is.EqualTo(new[] { "gate-1", "gate-2", "gate-3" }));
    }

    /// <summary>A handle is never given twice, also once the oldest links were pushed out.</summary>
    [Test]
    public void AHandle_IsNeverGivenTwice_AlsoAfterTheOldestArePushedOut()
    {
        var links = GateLinks(new FakeTimeProvider());

        string[] handles = Keep(links, Limits.LinksKept + 2);

        Assert.Multiple(() =>
        {
            Assert.That(handles, Is.Unique);
            Assert.That(handles[^1], Is.EqualTo("gate-66"));
        });
    }

    /// <summary>The sixty-fifth link pushes out the first, and the sixty-four after it are still found.</summary>
    [Test]
    public void TheSixtyFifthLink_PushesOutTheFirst()
    {
        var links = GateLinks(new FakeTimeProvider());

        string[] handles = Keep(links, Limits.LinksKept + 1);

        Assert.Multiple(() =>
        {
            Assert.That(links.Find(handles[0]), Is.Null);
            Assert.That(links.Find(handles[1]), Is.Not.Null);
            Assert.That(links.Find(handles[^1]), Is.Not.Null);
        });
    }

    /// <summary>A link is found, with what the server gave, until a second before its time, and not at it.</summary>
    [Test]
    public void ALink_IsFoundJustBeforeItsTime_AndNotAtIt()
    {
        var clock = new FakeTimeProvider();
        var links = GateLinks(clock);
        DateTimeOffset keptAt = clock.GetUtcNow();
        string handle = links.Keep(Address, Picture).Handle;

        clock.Advance(Limits.LinksLastFor - TimeSpan.FromSeconds(1));
        ServerLink? justBefore = links.Find(handle);
        clock.Advance(TimeSpan.FromSeconds(1));
        ServerLink? atItsTime = links.Find(handle);

        Assert.Multiple(() =>
        {
            Assert.That(justBefore, Is.EqualTo(new ServerLink(handle, Address, Picture, keptAt)));
            Assert.That(atItsTime, Is.Null);
        });
    }

    /// <summary>The link's own address, written where a handle goes, finds nothing.</summary>
    [Test]
    public void TheLinksOwnAddress_FindsNothing()
    {
        var links = GateLinks(new FakeTimeProvider());
        links.Keep(Address, Picture);

        Assert.That(links.Find(Address), Is.Null);
    }

    /// <summary>Two links kept at the same moment each get a handle of their own.</summary>
    [Test]
    public async Task TwoKeepsAtOnce_EachGetAHandleOfTheirOwn()
    {
        var shared = 0;
        for (var round = 0; round < Rounds; round++)
        {
            var links = GateLinks(new FakeTimeProvider());
            string[] handles = await AtOnce.RunAsync(Handle, Handle);
            if (handles[0] == handles[1]) shared++;

            string Handle() => links.Keep(Address, Picture).Handle;
        }

        Assert.That(shared, Is.Zero, "rounds in which two keeps got the same handle");
    }
}
