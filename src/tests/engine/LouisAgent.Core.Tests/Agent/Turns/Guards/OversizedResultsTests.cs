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

    /// <summary>The framed part of a result, from its first opening line to its end.</summary>
    private static string FramedPart(string result) =>
        result[result.IndexOf("<outside-text ", StringComparison.Ordinal)..];

    /// <summary>The summary model reads the output inside a frame named by the tool.</summary>
    [Test]
    public async Task TheSummaryModel_ReadsTheOutputFramed()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "a page of p")));

        await new OversizedResults(model, Turns).SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        string asked = model.Requests.Single().Messages.Last().Text;
        Assert.That(asked, Does.Contain("Output:\n<outside-text kind=\"tool-result\" name=\"FetchUrl\" boundary=\"")
            .And.Contain("‹outside-text kind=\"web-page\""));
    }

    /// <summary>The summary comes back framed as the tool's result, and the frame closes.</summary>
    [Test]
    public async Task TheSummary_ComesBackFramed_AsTheToolsResult()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "a page of p")));

        string result = await new OversizedResults(model, Turns)
            .SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Contain("Summary:\n<outside-text kind=\"tool-result\" name=\"FetchUrl\" "));
            Assert.That(OutsideText.TryReadInside(FramedPart(result), out string? inside) ? inside : null,
                Is.EqualTo("a page of p"));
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
    /// them.
    /// </summary>
    [Test]
    public async Task TheSummaryModel_ReadsThePrinciplesFirst_ThenItsOwnInstruction()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "a page of p")));
        var summaries = ChatPipeline.BuildSummaryClient(model, usageSink: null, usageMapper: null);

        await new OversizedResults(summaries, Turns).SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        var sent = model.Requests.Single().Messages;
        Assert.Multiple(() =>
        {
            Assert.That((sent[0].Role, sent[0].Text),
                Is.EqualTo((ChatRole.System, PromptCatalog.Get(SkillFiles.Principles)!.Body)));
            Assert.That((sent[1].Role, sent[1].Text),
                Is.EqualTo((ChatRole.System, MessageText.Format(AgentToolMessage.SummarySystemPrompt))));
        });
    }

    /// <summary>The same result summarised twice sends the same bytes, so a recorded summary replays.</summary>
    [Test]
    public async Task TheSameResult_AsksForItsSummaryInTheSameBytes()
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "a page of p")),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "a page of p")));
        var guard = new OversizedResults(model, Turns);

        await guard.SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");
        await guard.SummariseAsync("FetchUrl", "{}", BigPage(), "read the page");

        Assert.That(model.Requests[1].Messages.Select(message => message.Text),
            Is.EqualTo(model.Requests[0].Messages.Select(message => message.Text)));
    }
}
