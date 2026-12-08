using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Limits;
using System.Text.Json;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Tests.Turns;

/// <summary>
/// What a developer types into an IDE chat is personal data once the host runs for anyone else, so by default Rider's
/// host logs that a prompt arrived and how long it was, its raw parameters and its text each a keyed hash and a length;
/// LOG_CONTENT=full shows the text, on the developer's own machine. Played through the scripted console of
/// AcpTranscriptTests; the protocol on stdout is AcpTranscript.json's.
/// </summary>
[NonParallelizable]
public class PromptHandlerLogTests
{
    /// <summary>What the developer types, words a log must not show by default.</summary>
    private const string Words = "Ek is in Malmesbury, wat kan ek kook?";

    /// <summary>What the host writes to stderr for one prompt, under this log mode.</summary>
    private static async Task<string> StderrOfAPromptAsync(LogContentMode mode)
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        string folder = Directory.CreateTempSubdirectory("acp-log-").FullName.Replace('\\', '/');
        try
        {
            AgentLogging.Configure(null, mode);
            var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(),
                new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Melktert."))),
                TestPaths.Agent(), new EngineLimits()).WithAudit(InMemoryAuditSink.Shared).Build();
            var console = new ScriptedConsole();
            Task run = new AcpServer(engine, new AcpLimits(), usageInChat: false, console.Input, console.Output)
                .RunAsync();

            console.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
            await console.LinesAsync(1);
            console.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
            var lines = await console.LinesAsync(2);
            string session = JsonDocument.Parse(lines[1]).RootElement.GetProperty("result").GetProperty("sessionId")
                .GetString()!;
            console.Send(
                $$$"""{"jsonrpc":"2.0","id":3,"method":"session/prompt","params":{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"{{{Words}}}"}]}}""");
            console.End();
            await run.WaitAsync(TimeSpan.FromSeconds(30));
            return stderr.ToString();
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>By default the prompt and its raw parameters are each a hash and a length.</summary>
    [Test]
    public async Task ByDefault_ThePromptAndItsRawParameters_AreHashesAndLengths()
    {
        string log = await StderrOfAPromptAsync(LogContentMode.Hashed);

        Assert.That(log, Does.Not.Contain("Malmesbury").And.Not.Contain("kook"));
        Assert.That(log, Does.Match(@"Raw parameters:\s*#[0-9a-f]{12} \(\d+\)"));
        Assert.That(log, Does.Match(@"Prompt: \d+ chars: #[0-9a-f]{12} \(\d+\)"),
            "the count of characters stays; the text is a hash");
    }

    /// <summary>Under LOG_CONTENT=full the log shows the raw parameters and the words.</summary>
    [Test]
    public async Task UnderFull_TheyAreAsBefore()
    {
        string log = await StderrOfAPromptAsync(LogContentMode.Full);

        Assert.That(log, Does.Contain("Raw parameters:").And.Contain(Words));
        Assert.That(log, Does.Contain($"chars: {Words}"));
    }
}
