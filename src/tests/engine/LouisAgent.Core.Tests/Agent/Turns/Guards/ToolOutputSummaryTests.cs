using LouisAgent.Core.Agent.Turns.Guards;

namespace LouisAgent.Core.Tests.Agent.Turns.Guards;

/// <summary>
/// A summary is used only when it reports the output: a line on what it is and its facts. One that greets, answers
/// the person, or talks about itself is refused, and so is one with nothing in it.
/// </summary>
public class ToolOutputSummaryTests
{
    /// <summary>A summary of a page that reports it.</summary>
    private static readonly ToolOutputSummary Reported =
        new("The getting-started page", ["The page shows a two-file program.", "Program.cs starts the host."]);

    /// <summary>A summary that reports the output is fit, and reads as its line and then a fact to a line.</summary>
    [Test]
    public void ASummaryThatReports_IsFit_AndReadsLineByLine()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Reported.Fault(), Is.Null);
            Assert.That(Reported.Text(), Is.EqualTo(
                "Output: The getting-started page\n- The page shows a two-file program.\n- Program.cs starts the host."));
        });
    }

    /// <summary>
    /// A greeting, an answer to the person, and talk about what it is doing each speak instead of reporting, wherever
    /// the speaking sits.
    /// </summary>
    [TestCase("Hello! Thanks for asking about the page.", "Happy to help.")]
    [TestCase("The getting-started page", "I can't give you a complete, verified program from what I have.")]
    [TestCase("The getting-started page", "Yes, you can run it with dotnet run.")]
    [TestCase("Let me condense the output for you.", "Here is a summary of the page.")]
    [TestCase("The page", "The program, as far as I’m able to tell, has two files.")]
    public void ASummaryThatSpeaks_IsRefused(string output, string fact)
    {
        var speaking = new ToolOutputSummary(output, [fact]);

        Assert.That(speaking.Fault(), Is.EqualTo(SummaryFault.Speaks));
    }

    /// <summary>
    /// Facts that open with words a report uses, or quote "you" from the page, are not speaking.
    /// </summary>
    [TestCase("The guide says you set the key with dotnet user-secrets.")]
    [TestCase("No tests failed.")]
    [TestCase("Could not load file Orders.csv.")]
    public void AReportThatOpensOrQuotesLikeSpeech_IsFit(string fact)
    {
        var reported = new ToolOutputSummary("The test run", [fact]);

        Assert.That(reported.Fault(), Is.Null);
    }

    /// <summary>A summary with no fact, or an empty line, holds nothing to use.</summary>
    [Test]
    public void ASummaryWithNothingInIt_IsRefused()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new ToolOutputSummary("The page", []).Fault(), Is.EqualTo(SummaryFault.NoFacts));
            Assert.That(new ToolOutputSummary("The page", null!).Fault(), Is.EqualTo(SummaryFault.NoFacts));
            Assert.That(new ToolOutputSummary(" ", ["A fact."]).Fault(), Is.EqualTo(SummaryFault.BlankField));
            Assert.That(new ToolOutputSummary("The page", ["A fact.", ""]).Fault(),
                Is.EqualTo(SummaryFault.BlankField));
        });
    }
}
