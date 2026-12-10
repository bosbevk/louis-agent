using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Answers;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;

namespace LouisAgent.Web.Evals.Tests.Words;

/// <summary>Every part of the eval pages has its words, and a count says one or many as it should (ADR 0132).</summary>
public class EvalsWordsTests
{
    /// <summary>No part of the pages is left without its words.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(Enum.GetValues<EvalsPart>().Where(part => string.IsNullOrWhiteSpace(EvalsWords.Words[part])),
            Is.Empty);

    /// <summary>One is said in the one's words, any other count in the many's.</summary>
    [Test]
    public void ACount_SaysOneOrMany()
    {
        Assert.That(EvalsWords.Count(1, EvalsPart.Repeat, EvalsPart.Repeats), Is.EqualTo("1 repeat"));
        Assert.That(EvalsWords.Count(3, EvalsPart.Repeat, EvalsPart.Repeats), Is.EqualTo("3 repeats"));
        Assert.That(EvalsWords.Count(0, EvalsPart.Conversation, EvalsPart.Conversations),
            Is.EqualTo("0 conversations"));
    }

    /// <summary>A known cost is said as money, and one no one knows is said as unknown, never 0.</summary>
    [Test]
    public void ACost_IsMoneyWhenKnown_AndUnknownWhenNot()
    {
        Assert.That(EvalsWords.SayCost(0.0123m, "USD"), Is.EqualTo("$0.012"));
        Assert.That(EvalsWords.SayCost(null, "USD"), Is.EqualTo("unknown"));
    }

    /// <summary>A count of marks says how many were met, of how many.</summary>
    [Test]
    public void ACountOfMarks_SaysMetOfHowMany() =>
        Assert.That(EvalsWords.SayMet(new MarkCount(2, 3)), Is.EqualTo("2 of 3"));

    /// <summary>A finished run's line says how many passed; one that didn't finish says how many were graded.</summary>
    [Test]
    public void ARunsPassedLine_SaysGradedOnlyWhenItDidNotFinish()
    {
        Assert.That(EvalsWords.SayPassedOf(Run(RunStatus.Finished)), Is.EqualTo("of 1 passed"));
        Assert.That(EvalsWords.SayPassedOf(Run(RunStatus.Stopped)), Is.EqualTo("of 1 graded passed"));
    }

    /// <summary>A time is said in its two largest parts, from seconds alone up to hours and minutes.</summary>
    [Test]
    public void ATime_IsSaidInItsTwoLargestParts()
    {
        Assert.That(EvalsWords.FormatTime(TimeSpan.FromSeconds(33)), Is.EqualTo("33 s"));
        Assert.That(EvalsWords.FormatTime(new TimeSpan(0, 6, 12)), Is.EqualTo("6 min 12 s"));
        Assert.That(EvalsWords.FormatTime(new TimeSpan(1, 2, 5)), Is.EqualTo("1 h 2 min"));
    }

    /// <summary>A run of one conversation, ended as given.</summary>
    private static EvalRun Run(RunStatus status) =>
        new("20261209-063633-guide", "guide", "louis-agent-guide", null, null, RunKind.Live, 1,
            new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero), [new ConversationRun("guide-what-is", 1, [])])
        {
            Status = status
        };
}
