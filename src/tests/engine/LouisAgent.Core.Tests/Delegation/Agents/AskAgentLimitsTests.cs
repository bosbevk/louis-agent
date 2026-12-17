using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Delegation;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.Time.Testing;
using static LouisAgent.Core.Tests.Delegation.FakePeer;

namespace LouisAgent.Core.Tests.Delegation.Agents;

/// <summary>
/// The limits an ask keeps: a child that takes too long is
/// stopped and deleted, a turn's asks are capped (outside a turn, per minute), what a failed child was charged still
/// reaches the ledger, a follow-up that fails closes the conversation, and a chat keeps only so many open.
/// </summary>
public class AskAgentLimitsTests
{
    /// <summary>The asker, who may ask testprod in its voice and its subagent.</summary>
    private static readonly FakeIdentity Guide =
        new("guide", voice: "testprod/voice-en", calls: ["testprod", "testprod.researcher"]);

    /// <summary>The identities this instance runs.</summary>
    private static readonly IReadOnlyList<IAgentIdentity> Identities =
        [Guide, new FakeIdentity("testprod", voice: "testprod/voice-en")];

    /// <summary>The tools on this peer and the host's pairs, with the test's clock, ledger and limits.</summary>
    private static AskAgentTools Tools(HttpMessageHandler handler, DelegationLimits? limits = null,
        TimeProvider? time = null, IUsageSink? sink = null) =>
        new(Peers, Identities, "the-key", limits ?? new DelegationLimits(), http: new HttpClient(handler), time: time,
            usageSink: sink, pairs: TestPairs.Host);

    /// <summary>Asks an address as the guide, on the host's default pair.</summary>
    private static async Task<string> AskAsync(AskAgentTools tools, string address = "testprod")
    {
        using var _ = TurnIdentity.Use(TurnIdentity.Of(Guide));
        return await tools.AskAgent(address, "Is a dog allowed?", TestPairs.Model, TestPairs.Effort);
    }

    /// <summary>
    /// A child that doesn't answer in time is an error the model can handle; it is deleted, and nothing is charged.
    /// </summary>
    [Test]
    public async Task ATimeout_IsAnError_TheChildIsDeleted_AndNothingIsCharged()
    {
        var handler = new SlowPeer();
        var sink = new ListUsageSink();

        string answer;
        var limits = new DelegationLimits { PeerTimeout = TimeSpan.FromMilliseconds(200) };
        using (UsageScope.Begin(session: "sess_guide", turn: 1))
            answer = await AskAsync(Tools(handler, limits, sink: sink));

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.Contain("didn't finish within"));
            Assert.That(handler.Deleted, Is.True);
            Assert.That(sink.Records, Is.Empty, "no usage arrived, so no zero record");
        });
    }

    /// <summary>
    /// An agent that didn't answer in time may have done anything by then, so the ask reports its outcome unknown.
    /// </summary>
    [Test]
    public async Task AnAskPastItsLimit_ReportsItsOutcomeUnknown()
    {
        var limits = new DelegationLimits { PeerTimeout = TimeSpan.FromMilliseconds(200) };
        using var effect = EffectOutcome.Watch();

        string answer = await AskAsync(Tools(new SlowPeer(), limits));

        Assert.That(answer, Does.Contain("didn't finish within"));
        Assert.That(effect.IsUnknown, Is.True);
    }

    /// <summary>
    /// A follow-up that isn't answered in time reports its outcome unknown, and the answered ask before it doesn't.
    /// </summary>
    [Test]
    public async Task AFollowUpPastItsLimit_ReportsItsOutcomeUnknown()
    {
        var limits = new DelegationLimits { PeerTimeout = TimeSpan.FromSeconds(2) };
        var tools = Tools(new SlowPeer(answers: 1), limits);
        using var chat = SubSessionRegistry.Use(new SubSessionRegistry(limits));
        using var effect = EffectOutcome.Watch();

        string first = await AskAsync(tools);
        bool unknownAfterTheFirst = effect.IsUnknown;
        string second = await AskAsync(tools);

        Assert.Multiple(() =>
        {
            Assert.That(first, Does.Contain("14/14 tests pass."));
            Assert.That(unknownAfterTheFirst, Is.False);
            Assert.That(second, Does.Contain("didn't finish within"));
            Assert.That(effect.IsUnknown, Is.True);
        });
    }

    /// <summary>
    /// No agent twice in a chain of asks, as a cook can't call a cook but can call a recipe subagent: an agent already
    /// above the asker, or the asker itself, is refused before anything is sent; one that isn't is asked.
    /// </summary>
    [Test]
    public async Task AnAgentAlreadyInTheChain_IsRefused_AnotherIsAsked()
    {
        var handler = Peer();

        string again, back, other;
        using (TurnChain.Use(["guide", "testprod.researcher"]))
        {
            again = await AskAsync(Tools(handler), "testprod.researcher");
            other = await AskAsync(Tools(handler));
        }

        using (TurnChain.Use(["testprod", "guide"]))
            back = await AskAsync(Tools(handler));

        Assert.Multiple(() =>
        {
            Assert.That(again, Does.StartWith("Error:").And.Contain("testprod.researcher").And.Contain("loop"));
            Assert.That(back, Does.StartWith("Error:").And.Contain("testprod"), "the voice it was asked by");
            Assert.That(other, Does.Not.StartWith("Error:"));
            Assert.That(Calls(handler).Count(call => call == "POST /v1/sessions"), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// An ask that would open an agent past the deepest level this instance allows (Limits:Delegation:MaxDepth) is
    /// refused; one level above it is asked.
    /// </summary>
    [Test]
    public async Task PastTheDeepestLevel_AnAskIsRefused()
    {
        var handler = Peer();
        var limits = new DelegationLimits { MaxDepth = 2 };

        string tooDeep, deepest;
        using (TurnDepth.Use(2))
            tooDeep = await AskAsync(Tools(handler, limits));
        using (TurnDepth.Use(1))
            deepest = await AskAsync(Tools(handler, limits));

        Assert.Multiple(() =>
        {
            Assert.That(tooDeep, Does.StartWith("Error:").And.Contain("Limits:Delegation:MaxDepth").And.Contain("2"));
            Assert.That(deepest, Does.Not.StartWith("Error:"));
        });
    }

    /// <summary>Outside a turn (an MCP call) the cap is per minute, not for ever, and it is the host's.</summary>
    [Test]
    public async Task OutsideATurn_TheCapIsPerMinute_NotForever()
    {
        var time = new FakeTimeProvider(DateTimeOffset.Parse("2026-10-13T10:00:00Z"));
        var limits = new DelegationLimits { AsksPerTurn = 2 };
        var tools = Tools(Peer(), limits, time);

        for (int ask = 0; ask < limits.AsksPerTurn; ask++)
            Assert.That(await AskAsync(tools), Does.Not.StartWith("Error"));
        string refused = await AskAsync(tools);
        time.Advance(CallSlots.NoTurnWindow);
        string later = await AskAsync(tools);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("in the last minute"));
            Assert.That(later, Does.Not.StartWith("Error"), "a minute later it works again");
        });
    }

    /// <summary>A child that failed after some work still rolls up what it was charged.</summary>
    [Test]
    public async Task AFailedChild_StillRollsUpWhatItWasCharged()
    {
        var sink = new ListUsageSink();

        string answer;
        using (UsageScope.Begin(session: "sess_guide", turn: 1))
            answer = await AskAsync(Tools(Peer(Replies(FailedStream)), sink: sink));

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("the model refused"));
            Assert.That((sink.Records.Single().Requests, sink.Records.Single().Cost?.Amount),
                Is.EqualTo(((int?)2, (decimal?)0.002m)));
        });
    }

    /// <summary>
    /// A follow-up that fails leaves the child's turn in an unknown state, so the conversation is closed and the next
    /// ask starts clean.
    /// </summary>
    [Test]
    public async Task AFollowUpThatFails_ClosesTheConversation()
    {
        var handler = Peer(Replies(AnswerStream, FailedStream));
        var chat = new SubSessionRegistry(new DelegationLimits());
        var tools = Tools(handler);

        string answer;
        using (SubSessionRegistry.Use(chat))
        {
            await AskAsync(tools);
            answer = await AskAsync(tools);
        }

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.Contain("the model refused"));
            Assert.That(handler.Requests.Last().Method, Is.EqualTo(HttpMethod.Delete));
            Assert.That(chat.Open, Is.Empty);
        });
    }

    /// <summary>A chat that keeps more than it may closes the oldest conversation on the peer.</summary>
    [Test]
    public async Task PastTheChatsCap_TheOldestConversation_IsDeletedOnThePeer()
    {
        var handler = PeerWithIds();
        var chat = new SubSessionRegistry(new DelegationLimits { OpenSubSessions = 1 });
        var tools = Tools(handler);

        using (SubSessionRegistry.Use(chat))
        using (UsageScope.Begin(session: "sess_guide", turn: 1))
        {
            await AskAsync(tools);
            await AskAsync(tools, "testprod.researcher");
        }

        Assert.Multiple(() =>
        {
            Assert.That(Calls(handler).Where(call => call.StartsWith("DELETE")),
                Is.EqualTo(new[] { "DELETE /v1/sessions/sess_1" }));
            Assert.That(chat.Open.Select(open => open.SessionId), Is.EqualTo(new[] { "sess_2" }));
        });
    }
}
