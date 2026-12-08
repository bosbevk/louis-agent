using System.Text.Json;
using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Tests.Turns;

/// <summary>
/// Every way out of the server's read loop waits for the requests it started, a failure too: if stdin breaks while a
/// prompt is answering, the prompt still answers before the server's run ends with the failure.
/// </summary>
public class RequestsJoinedOnEveryWayOutTests
{
    /// <summary>The prompt's request id in the script below.</summary>
    private const int PromptId = 3;

    /// <summary>
    /// A stdin that breaks mid-prompt ends the run with its failure, but only after the prompt's reply.
    /// </summary>
    [Test]
    public async Task AStdinThatBreaksMidPrompt_StillWaitsForThePromptsReply()
    {
        var model = new FakeChatClient(_ =>
        {
            // Slow enough that the break comes first.
            Thread.Sleep(300);
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done."));
        });
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var console = new ScriptedConsole();
        string folder = Directory.CreateTempSubdirectory("acp-break-").FullName.Replace('\\', '/');
        var input = new StdinThatBreaks(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""",
            $$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""",
            console);
        try
        {
            var run = Task.Run(() => new AcpServer(engine, new AcpLimits(), usageInChat: false, input, console.Output)
                .RunAsync());

            await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(10)));
            bool repliedBeforeTheEnd = console.Output.Lines.Any(IsThePromptsReply);

            Assert.Multiple(() =>
            {
                Assert.That(run.IsFaulted, Is.True, "the break still ends the run");
                Assert.That(repliedBeforeTheEnd, Is.True, "the run waited for the prompt first");
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Whether a line is the prompt's reply.</summary>
    private static bool IsThePromptsReply(string line)
    {
        var root = JsonDocument.Parse(line).RootElement;
        return root.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number &&
               id.GetInt32() == PromptId && root.TryGetProperty("result", out _);
    }

    /// <summary>
    /// Stdin as the test plays it: the two opening lines, then the prompt for the session the server opened, then a
    /// broken pipe.
    /// </summary>
    private sealed class StdinThatBreaks(string initialize, string openSession, ScriptedConsole console) : TextReader
    {
        private int _read;

        /// <summary>
        /// The next line, waiting for the session's id before the prompt; after the prompt, the break.
        /// </summary>
        public override string? ReadLine() => ++_read switch
        {
            1 => initialize,
            2 => openSession,
            3 => PromptFor(SessionOpened()),
            _ => throw new IOException("the pipe broke")
        };

        /// <summary>The session id from the server's answer to session/new.</summary>
        private string SessionOpened() =>
            JsonDocument.Parse(console.LinesAsync(2).GetAwaiter().GetResult()[1]).RootElement
                .GetProperty("result").GetProperty("sessionId").GetString()!;

        /// <summary>A prompt for that session.</summary>
        private static string PromptFor(string session) =>
            $$$"""{"jsonrpc":"2.0","id":{{{PromptId}}},"method":"session/prompt","params":{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"hello"}]}}""";
    }
}
