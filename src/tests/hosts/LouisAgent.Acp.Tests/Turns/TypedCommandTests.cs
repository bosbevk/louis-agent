using System.Text.Json;
using LouisAgent.Acp.Config;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;

namespace LouisAgent.Acp.Tests.Turns;

/// <summary>
/// A command typed in Rider's chat is answered by the engine: the answer comes as the reply's words, and the model is
/// never asked, so it costs nothing.
/// </summary>
public class TypedCommandTests
{
    /// <summary>A command is answered in Rider's chat with no request to the model, a mistyped one too.</summary>
    [TestCase("/help", "- /help: lists what you can type")]
    [TestCase("/tools", "Runs without asking you:\n- CreateSkill: \"")]
    [TestCase("/usgae", "I don't know /usgae, did you mean /usage?")]
    public async Task ACommand_IsAnswered_WithoutTheModel(string command, string answer)
    {
        var model = new FakeChatClient();
        var ledger = new ListUsageSink();
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithUsage(ledger).WithAudit(InMemoryAuditSink.Shared).Build();

        var lines = await SendAsync(engine, command);

        Assert.Multiple(() =>
        {
            Assert.That(lines.Select(Words), Has.Some.Contains(answer));
            Assert.That(model.Requests, Is.Empty, "the model was asked");
            Assert.That(ledger.Records, Is.Empty);
        });
    }

    /// <summary>Every line Rider is sent for a new session and this one prompt in it.</summary>
    private static async Task<IReadOnlyList<string>> SendAsync(AgentEngine engine, string prompt)
    {
        string folder = Directory.CreateTempSubdirectory("acp-command-").FullName.Replace('\\', '/');
        try
        {
            var console = new ScriptedConsole();
            var server = new AcpServer(engine, new AcpLimits(), usageInChat: false, console.Input, console.Output);
            Task run = server.RunAsync();

            // The prompt names its session, so the session is opened first and its id read from the reply.
            console.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
            await console.LinesAsync(1);
            console.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
            var opened = await console.LinesAsync(2);
            string session = JsonDocument.Parse(opened[1]).RootElement.GetProperty("result").GetProperty("sessionId")
                .GetString()!;
            console.Send(
                $$$"""{"jsonrpc":"2.0","id":3,"method":"session/prompt","params":{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"{{{prompt}}}"}]}}""");
            console.End();
            await run.WaitAsync(TimeSpan.FromSeconds(30));

            return console.Output.Lines;
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The words a line adds to the reply; none when it is another kind of line.</summary>
    private static string Words(string line)
    {
        var root = JsonDocument.Parse(line).RootElement;
        if (!root.TryGetProperty("params", out var sent)) return "";
        if (!sent.TryGetProperty("update", out var update)) return "";
        if (!update.TryGetProperty("content", out var content)) return "";
        return content.TryGetProperty("text", out var text) ? text.GetString()! : "";
    }
}
