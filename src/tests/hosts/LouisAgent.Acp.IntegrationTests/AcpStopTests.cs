using System.Text.Json;
using LouisAgent.Acp.TestHost;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Acp.IntegrationTests;

/// <summary>
/// FX281, end to end: the ACP server started as Rider starts it, on piped stdin, and stopped by the operating system
/// while a prompt runs and the server waits for another line. The prompt's cancelled reply reaches stdout, and only
/// then is the host disposed, inside the five-second grace.
/// </summary>
[Category("Integration")]
public class AcpStopTests
{
    /// <summary>The prompt's request id in the script below.</summary>
    private const int PromptId = 3;

    /// <summary>
    /// Words of core's <c>RunAbandoned</c> log line, which the host writes when it leaves a run behind.
    /// </summary>
    private const string RunAbandonedWords = "so the host stops without it";

    /// <summary>How long the stop may take: the host's grace, five seconds, and room for a slow machine.</summary>
    private static readonly TimeSpan StopAllowance = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long, once the model has the prompt, before the stop is sent, so the server is back waiting on stdin. A
    /// separate process gives no sign of that wait, so this is a pause, not a signal; it errs long, since a stop sent
    /// before the read would still pass and prove less.
    /// </summary>
    private static readonly TimeSpan BackAtTheRead = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// A stop mid-prompt, with the server waiting on stdin, sends the cancelled reply before the host is disposed,
    /// and the process ends cleanly.
    /// </summary>
    [Test]
    public async Task AStopMidPrompt_SendsTheCancelledReply_BeforeTheHostIsDisposed()
    {
        string folder = Directory.CreateTempSubdirectory("acp-stop-").FullName.Replace('\\', '/');
        try
        {
            // Disposed before the folder is deleted, so a process still running in it is ended first.
            using var server = AcpProcess.Start(folder);

            // Open a session, send a prompt, and wait until it reaches the model and the server reads again.
            server.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
            await server.WaitForReplyAsync(1);
            server.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
            string session = JsonDocument.Parse(await server.WaitForReplyAsync(2)).RootElement.GetProperty("result")
                .GetProperty("sessionId").GetString()!;
            server.Send(
                $$$"""{"jsonrpc":"2.0","id":{{{PromptId}}},"method":"session/prompt","params":{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"hello"}]}}""");
            await server.WaitForErrorLineAsync(ModelThatWaitsForTheStop.AskedLine);
            await Task.Delay(BackAtTheRead);

            var stopped = DateTime.UtcNow;
            server.AskToStop();
            bool ended = await server.EndsWithinAsync(StopAllowance);
            var took = DateTime.UtcNow - stopped;

            var lines = server.Lines;
            int reply = lines.FindIndex(line => IsTheCancelledReply(line));
            int disposed = lines.IndexOf(DisposalWitness.Line);
            Assert.Multiple(() =>
            {
                Assert.That(ended, Is.True, $"the server ended within {StopAllowance}");
                Assert.That(reply, Is.GreaterThanOrEqualTo(0), "the prompt's cancelled reply reached stdout");
                Assert.That(disposed, Is.GreaterThan(reply), "the host was disposed only after the reply");
                Assert.That(server.ExitCode, Is.EqualTo(0), server.Errors);
                // The run finished and joined its requests, not abandoned when the grace ran out: a blocked read
                // would hold it the whole grace, and the host would say it left the run behind.
                Assert.That(took, Is.LessThan(AgentHostRun.ShutdownGrace), "the run ended well inside the grace");
                Assert.That(server.Errors, Does.Not.Contain(RunAbandonedWords), "the run was not left behind");
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Whether a line of stdout is the prompt's reply, stopped as cancelled.</summary>
    private static bool IsTheCancelledReply(string line)
    {
        if (!line.StartsWith('{')) return false;
        var root = JsonDocument.Parse(line).RootElement;
        bool isThePrompts = root.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number &&
                            id.GetInt32() == PromptId;
        return isThePrompts && root.TryGetProperty("result", out var result) &&
               result.TryGetProperty("stopReason", out var reason) && reason.GetString() == "cancelled";
    }
}
