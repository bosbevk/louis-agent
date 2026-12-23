using LouisAgent.Choices;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Hosting;

/// <summary>
/// With <c>Agent:ConsoleLog</c> at <c>warnings</c>, a program's chat has the terminal to itself: no line of the start
/// above it, and none for a tool the model calls.
/// </summary>
[NonParallelizable]
public class ConsoleLogTests
{
    /// <summary>The start and a tool's call leave no line on the terminal, and the answer is there.</summary>
    [Test]
    public async Task WithWarnings_NeitherTheStartNorACall_IsLoggedOnTheTerminal()
    {
        TerminalProgram program = await ChatAsync("warnings");

        Assert.Multiple(() =>
        {
            Assert.That(program.Errors, Does.Not.Contain("[INFO]").And.Not.Contain("[TOOL]"));
            Assert.That(program.Output, Does.Contain(TerminalProgram.Answer));
            Assert.That(program.Model.Requests, Has.Count.EqualTo(2), "the tool ran, and the model read its result");
        });
    }

    /// <summary>A program that sets nothing has them all, as it always did.</summary>
    [Test]
    public async Task WithNothingSet_TheStartAndACall_AreLoggedOnTheTerminal()
    {
        TerminalProgram program = await ChatAsync(consoleLog: null);

        Assert.That(program.Errors, Does.Contain("[INFO] ").And.Contain("[TOOL] -> FetchUrl(")
            .And.Contain("[TOOL] <- FetchUrl: "));
    }

    /// <summary>A chat of one message, in which the model fetches a page and then answers.</summary>
    private static async Task<TerminalProgram> ChatAsync(string? consoleLog)
    {
        var program = new TerminalProgram("hello", "exit")
        {
            ConsoleLog = consoleLog,
            Model = new FakeChatClient(
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [CallToFetch()])),
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, TerminalProgram.Answer)))
        };
        await program.RunAsync(host => host.RunCliAsync([], [TestToolset.Web.Wire()]));
        return program;
    }

    /// <summary>The model asking for a page, a new call for each chat, since the engine marks those it ran.</summary>
    private static FunctionCallContent CallToFetch()
    {
        var arguments = new Dictionary<string, object?> { ["url"] = "https://example.com/" };
        return new FunctionCallContent("c1", nameof(FakeWebTools.FetchUrl), arguments);
    }
}
