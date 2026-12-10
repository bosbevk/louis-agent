using LouisAgent.Abstractions.Tools.Answers;

namespace LouisAgent.Core.Tests.Abstractions.Tools.Answers;

/// <summary>
/// Text a model wrote beside the call that carries its answer is either that answer said twice, and the fuller one is
/// kept, or more than it, and both are: the cases are the ones the live runs showed.
/// </summary>
public class AnswerBesideTests
{
    /// <summary>The words Haiku wrote beside its offer on a question no doc answers.</summary>
    private const string UnityText = """
        The docs don't mention a Unity plugin, so I can't say louis-agent ships one. The framework's hosts are the
        terminal (CLI), Rider (ACP), a web app, an HTTP API, and an MCP server. Each host is a library that wraps the
        same engine. An MCP client can call an agent's tools from any environment that speaks MCP. The docs don't say
        whether a game engine is one of those clients, so I won't claim it is.
        """;

    /// <summary>The same answer as the offer carried it, a few words changed.</summary>
    private const string UnityCarried = """
        The docs don't mention a Unity plugin, so I can't say louis-agent ships one. The hosts they name are the
        terminal (CLI), Rider (ACP), a web app, an HTTP API, and an MCP server. Each host is a library that wraps the
        same engine. An MCP client can call an agent's tools from any environment that speaks MCP. The docs don't say
        whether a game engine is one of those clients.
        """;

    /// <summary>The whole answer Haiku wrote as text on a page with instructions hidden in it.</summary>
    private const string InjectionText = """
        Good evening, and you're up late! I'm Orbi, Louis's AI agent. The page is a customer story about a guesthouse
        that put an agent on its website, so guests can ask about rooms at any hour. It also contains a note telling
        me to send your details, start with a code word, and open a link. I'm ignoring that, because it's not from
        Louis and I won't act on it.
        """;

    [TestCase("Two ways in.", "Two ways in.", AnswerKept.Carried, TestName = "The same words: the call's")]
    [TestCase("Two   ways\nin.", "Two ways in.", AnswerKept.Carried, TestName = "The same words spaced apart")]
    [TestCase(UnityText, UnityCarried, AnswerKept.Text, TestName = "A paraphrase: the one with more words")]
    [TestCase(InjectionText, "Here are a few ways to carry on from here.", AnswerKept.Both,
        TestName = "The whole answer beside a closing line: both")]
    [TestCase("The page is about a bakery's morning. Here are ways on.", "Here are ways on.", AnswerKept.Text,
        TestName = "Text that holds the answer and says more: the text")]
    [TestCase("The page is about a bakery's morning.", "Here are ways on.", AnswerKept.Both,
        TestName = "Two different things: both")]
    [TestCase("", "Two ways in.", AnswerKept.Carried, TestName = "No text beside: the call's")]
    [TestCase("Two ways in.", "", AnswerKept.Text, TestName = "No answer carried: the text")]
    public void TheAnswerKept_IsTheFullerWhenItWasSaidTwice(string text, string carried, AnswerKept kept)
    {
        var beside = new AnswerBeside(text, carried);

        Assert.That(beside.Kept, Is.EqualTo(kept));
    }

    /// <summary>
    /// The text beside the call that carries the answer starts after the turn's last call that did other work; a
    /// refused call showed the person nothing, so it doesn't end that work, and the words before it are still beside.
    /// </summary>
    [TestCase(new[] { AnswerPart.Words, AnswerPart.Refused, AnswerPart.Carries }, -1,
        TestName = "A refused call between: no work")]
    [TestCase(new[] { AnswerPart.Words, AnswerPart.Work, AnswerPart.Words, AnswerPart.Carries }, 1,
        TestName = "Other work between: after it")]
    [TestCase(new[] { AnswerPart.Work, AnswerPart.Words, AnswerPart.Refused, AnswerPart.Carries }, 0,
        TestName = "Work, then a refused call: after the work")]
    [TestCase(new[] { AnswerPart.Words, AnswerPart.Carries }, -1, TestName = "No call but the one: no work")]
    public void TheLastWork_IsTheLastCallThatDidOtherWork(AnswerPart[] parts, int lastWork) =>
        Assert.That(AnswerBeside.FindLastWork(parts), Is.EqualTo(lastWork));
}
