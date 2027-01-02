using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Agent.Turns.Guards;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns.Guards;

/// <summary>
/// A result too big for the chat stays framed whatever the guard does to it: the summary model reads it inside a
/// frame, the summary comes back inside one named by the tool, and a cut, when the summary fails, still closes.
/// </summary>
public class OversizedResultsTests
{
    /// <summary>The turn's limits, as a host keeps them by default.</summary>
    private static readonly TurnLimits Turns = new();

    /// <summary>A page the web pack framed, too big for the chat.</summary>
    private static string BigPage() =>
        new OutsideText(new OutsideSource(OutsideSourceKind.WebPage, "FetchUrl"),
            new string('p', Turns.ToolResultCharacters + 1)).Framed();

    /// <summary>The summary model's answer, as the record it is asked for.</summary>
    private const string Summary = """{"output":"A page","facts":["The page is all p."]}""";

    /// <summary>The summary model answering with this text.</summary>
    private static ChatResponse Answers(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>The framed part of a result, from its first opening line to its end.</summary>
    private static string FramedPart(string result) =>
        result[result.IndexOf("<outside-text ", StringComparison.Ordinal)..];

    /// <summary>The summary model reads the output inside a frame named by the tool.</summary>
    [Test]
    public async Task TheSummaryModel_ReadsTheOutputFramed()
    {
        var model = new FakeChatClient(_ => Answers(Summary));

        await new OversizedResults(model, Turns).SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        string asked = model.Requests.Single().Messages.Last().Text;
        Assert.That(asked, Does.Contain("Output:\n<outside-text kind=\"tool-result\" name=\"FetchUrl\" boundary=\"")
            .And.Contain("‹outside-text kind=\"web-page\""));
    }

    /// <summary>The summary comes back framed as the tool's result, and the frame closes.</summary>
    [Test]
    public async Task TheSummary_ComesBackFramed_AsTheToolsResult()
    {
        var model = new FakeChatClient(_ => Answers(Summary));

        string result = await new OversizedResults(model, Turns)
            .SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Contain("Summary:\n<outside-text kind=\"tool-result\" name=\"FetchUrl\" "));
            Assert.That(OutsideText.TryReadInside(FramedPart(result), out string? inside) ? inside : null,
                Is.EqualTo("Output: A page\n- The page is all p."));
        });
    }

    /// <summary>The summary model is asked for the record, by a schema that names its two parts.</summary>
    [Test]
    public async Task TheSummaryModel_IsAskedForTheRecord()
    {
        var model = new FakeChatClient(_ => Answers(Summary));

        await new OversizedResults(model, Turns).SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        var format = model.Requests.Single().Options!.ResponseFormat as ChatResponseFormatJson;
        Assert.That(format?.Schema?.GetRawText(), Does.Contain("\"output\"").And.Contain("\"facts\""));
    }

    /// <summary>
    /// An answer that isn't a report of the output, prose instead of the record, a record that greets or answers the
    /// person, or one with no facts, is never passed on: the agent gets the framed cut.
    /// </summary>
    [TestCase("a page of p")]
    [TestCase("""{"output":"Hello! Thanks for asking about the page.","facts":["Happy to help."]}""")]
    [TestCase("""{"output":"The page","facts":["I can't give you a complete, verified program from what I have."]}""")]
    [TestCase("""{"output":"Let me condense the output for you.","facts":["Here is a summary of the page."]}""")]
    [TestCase("""{"output":"The page","facts":[]}""")]
    public async Task AnAnswerThatDoesntReport_IsNeverPassedOn_TheCutIs(string answer)
    {
        var model = new FakeChatClient(_ => Answers(answer));

        string result = await new OversizedResults(model, Turns)
            .SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Not.Contain("Summary:"));
            Assert.That(result, Does.Contain("[truncated").And.Contain("\n<outside-text kind=\"tool-result\" "));
            Assert.That(OutsideText.TryReadInside(FramedPart(result), out _), Is.True, "the frame closes");
        });
    }

    /// <summary>When the summary fails, the cut is framed too, so its frame still closes.</summary>
    [Test]
    public async Task ACut_WhenTheSummaryFails_StaysFramedAndClosed()
    {
        var model = new FakeChatClient(_ => throw new HttpRequestException("boom"));

        string result = await new OversizedResults(model, Turns)
            .SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Contain("[truncated").And.Contain("\n<outside-text kind=\"tool-result\" "));
            Assert.That(OutsideText.TryReadInside(FramedPart(result), out _), Is.True, "the frame closes");
            Assert.That(result, Has.Length.LessThan(Turns.ToolResultCharacters + 500));
        });
    }

    /// <summary>
    /// The summary model, as the engine builds its client, reads the principles first, and its own instruction after
    /// them, in the same bytes whatever line ends the checkout gave the file.
    /// </summary>
    [Test]
    public async Task TheSummaryModel_ReadsThePrinciplesFirst_ThenItsOwnInstruction()
    {
        var model = new FakeChatClient(_ => Answers(Summary));
        var summaries = ChatPipeline.BuildSummaryClient(model, usageSink: null, usageMapper: null);

        await new OversizedResults(summaries, Turns).SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        var sent = model.Requests.Single().Messages;
        string principles = PromptCatalog.Get(SkillFiles.Principles)!.Body.ReplaceLineEndings("\n");
        Assert.Multiple(() =>
        {
            Assert.That((sent[0].Role, sent[0].Text), Is.EqualTo((ChatRole.System, principles)));
            Assert.That((sent[1].Role, sent[1].Text),
                Is.EqualTo((ChatRole.System, MessageText.Format(AgentToolMessage.SummarySystemPrompt))));
        });
    }

    /// <summary>The same result summarised twice sends the same bytes, so a recorded summary replays.</summary>
    [Test]
    public async Task TheSameResult_AsksForItsSummaryInTheSameBytes()
    {
        var model = new FakeChatClient(
            _ => Answers(Summary),
            _ => Answers(Summary));
        var guard = new OversizedResults(model, Turns);

        await guard.SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");
        await guard.SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        Assert.That(model.Requests[1].Messages.Select(message => message.Text),
            Is.EqualTo(model.Requests[0].Messages.Select(message => message.Text)));
    }
}
