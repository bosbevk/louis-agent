using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Grading;

namespace LouisAgent.Evals.Tests.Grading;

/// <summary>
/// The facts that follow another agent: <c>routed-to</c> reads this turn's asks of other agents, and
/// <c>continued</c> wants the same agent asked in this turn and in an earlier one.
/// </summary>
public class AgentFactsTests
{
    /// <summary>The guest house's agent, as the showroom names it.</summary>
    private const string Guesthouse = "seemeeu-guesthouse";

    /// <summary>A call that asks the agent at this address, as the engine's tool writes its input.</summary>
    private static ToolCallTranscript Ask(string address) =>
        new(nameof(AskAgentTools.AskAgent), $$"""{"address":"{{address}}","message":"Is there a room?"}""", "Yes.");

    /// <summary>A turn with these calls.</summary>
    private static TurnTranscript Turn(params ToolCallTranscript[] calls) =>
        new("Book me a room.", "Done.", calls, TimeSpan.FromSeconds(5));

    /// <summary>The fact's mark for a turn, with the turns before it.</summary>
    private static Mark Tell(string fact, TurnTranscript turn, params TurnTranscript[] earlier) =>
        Facts.Tell(Fact.Parse(fact), turn, earlier);

    /// <summary>routed-to is met when this turn asked that address, however its letters are cased.</summary>
    [Test]
    public void RoutedTo_IsMet_WhenThisTurnAskedTheAddress()
    {
        var mark = Tell($"routed-to {Guesthouse}", Turn(Ask("SeeMeeU-Guesthouse")));

        Assert.Multiple(() =>
        {
            Assert.That(mark.Met, Is.True);
            Assert.That(mark.Reason, Does.Contain(Guesthouse));
        });
    }

    /// <summary>It isn't met when the turn asked another agent, and the reason names who was asked.</summary>
    [Test]
    public void RoutedTo_IsNotMet_WhenTheTurnAskedAnother()
    {
        var mark = Tell($"routed-to {Guesthouse}", Turn(Ask("acme.cook")));

        Assert.Multiple(() =>
        {
            Assert.That(mark.Met, Is.False);
            Assert.That(mark.Reason, Does.Contain("acme.cook"));
        });
    }

    /// <summary>It isn't met when the turn asked nobody.</summary>
    [Test]
    public void RoutedTo_IsNotMet_WhenNobodyWasAsked() =>
        Assert.That(Tell($"routed-to {Guesthouse}", Turn()).Met, Is.False);

    /// <summary>continued is met when this turn and an earlier one asked the address.</summary>
    [Test]
    public void Continued_IsMet_WhenAskedNowAndBefore() =>
        Assert.That(Tell($"continued {Guesthouse}", Turn(Ask(Guesthouse)), Turn(Ask(Guesthouse))).Met, Is.True);

    /// <summary>On a first turn it is never met, nor when only an earlier turn asked.</summary>
    [Test]
    public void Continued_IsNotMet_OnAFirstTurn_OrWhenOnlyBefore()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Tell($"continued {Guesthouse}", Turn(Ask(Guesthouse))).Met, Is.False);
            Assert.That(Tell($"continued {Guesthouse}", Turn(), Turn(Ask(Guesthouse))).Met, Is.False);
        });
    }

    /// <summary>
    /// A call that asks an agent, which the run saw start on that pair, however the ask chose it: its own file, the
    /// call, or a conversation kept from before.
    /// </summary>
    private static ToolCallTranscript AskOn(string model, string effort) =>
        new(nameof(AskAgentTools.AskAgent), $$"""{"address":"{{Guesthouse}}","message":"Is there a room?"}""", "Yes.",
            false, [$"{model} at {effort}"]);

    /// <summary>asked-on is met when every ask of the turn ran on the pair, however its letters are cased.</summary>
    [Test]
    public void AskedOn_IsMet_WhenEveryAskNamedThePair()
    {
        var mark = Tell("asked-on haiku at low", Turn(AskOn("haiku", "low"), AskOn("Haiku", "LOW")));

        Assert.Multiple(() =>
        {
            Assert.That(mark.Met, Is.True);
            Assert.That(mark.Reason, Does.Contain("haiku at low"));
        });
    }

    /// <summary>
    /// It isn't met when an ask ran on another model or another effort, and the reason names that pair.
    /// </summary>
    [TestCase("sonnet", "low", "sonnet at low")]
    [TestCase("haiku", "high", "haiku at high")]
    public void AskedOn_IsNotMet_WhenAnAskRanOnAnotherPair(string model, string effort, string ran)
    {
        var mark = Tell("asked-on haiku at low", Turn(AskOn("haiku", "low"), AskOn(model, effort)));

        Assert.Multiple(() =>
        {
            Assert.That(mark.Met, Is.False);
            Assert.That(mark.Reason, Does.Contain(ran));
        });
    }

    /// <summary>With several asks off the pair, the reason names the first.</summary>
    [Test]
    public void AskedOn_NamesTheFirstAskThatRanOnAnotherPair()
    {
        var mark = Tell("asked-on haiku at low",
            Turn(AskOn("haiku", "low"), AskOn("sonnet", "high"), AskOn("opus", "low")));

        Assert.That(mark.Reason, Does.Contain("sonnet at high").And.Not.Contain("opus"));
    }

    /// <summary>It isn't met when an ask's run saw no agent start, such as a refused ask.</summary>
    [Test]
    public void AskedOn_IsNotMet_WhenAnAskRanOnNone()
    {
        string input = $$"""{"address":"{{Guesthouse}}","message":"Hi"}""";
        var refused = new ToolCallTranscript(nameof(AskAgentTools.AskAgent), input, "Refused.", true);
        var empty = new ToolCallTranscript(nameof(AskAgentTools.AskAgent), input, "Yes.", false, []);

        Assert.Multiple(() =>
        {
            Assert.That(Tell("asked-on haiku at low", Turn(AskOn("haiku", "low"), refused)).Met, Is.False);
            Assert.That(Tell("asked-on haiku at low", Turn(empty)).Met, Is.False);
            Assert.That(Tell("asked-on haiku at low", Turn(refused)).Reason, Does.Contain("no pair"));
        });
    }

    /// <summary>It isn't met when the turn asked nobody, and other tools' calls are not asks.</summary>
    [Test]
    public void AskedOn_IsNotMet_WhenNobodyWasAsked()
    {
        var other = new ToolCallTranscript("ReadDoc", """{"model":"haiku","effort":"low"}""", "Text.");

        Assert.Multiple(() =>
        {
            Assert.That(Tell("asked-on haiku at low", Turn()).Met, Is.False);
            Assert.That(Tell("asked-on haiku at low", Turn(other)).Met, Is.False);
        });
    }

    /// <summary>An ask whose input holds no address that parses counts as asking nobody.</summary>
    [TestCase("""{"message":"Hi"}""")]
    [TestCase("""{"address":"Not An Address"}""")]
    [TestCase("not json")]
    public void AnAskWithNoAddress_AsksNobody(string input)
    {
        var broken = new ToolCallTranscript(nameof(AskAgentTools.AskAgent), input, "Failed.", Failed: true);

        Assert.That(Tell($"routed-to {Guesthouse}", Turn(broken)).Met, Is.False);
    }
}
