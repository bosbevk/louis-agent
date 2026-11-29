using System.Text.Json;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Tests.Turns;

/// <summary>
/// FX278, Louis's pick C1 of #605's review: a prompt the host's stop catches mid-turn still gets its answer, a
/// "cancelled" stop reason, so Rider is told how its request ended rather than left waiting on a closed pipe.
/// </summary>
public class PromptStoppedByTheHostTests
{
    /// <summary>The prompt's request id in the script below.</summary>
    private const int PromptId = 3;

    /// <summary>A stop while the model is thinking ends the prompt with a cancelled reply.</summary>
    [Test]
    public async Task APromptTheStopCatchesMidTurn_IsAnsweredCancelled()
    {
        var model = new ModelThatWaitsForTheStop();
        var engine = new AgentEngine(new CompositeSkillProvider(), model, TestPaths.Agent());
        var console = new ScriptedConsole();
        using var stopping = new CancellationTokenSource();
        string folder = Directory.CreateTempSubdirectory("acp-stop-").FullName.Replace('\\', '/');
        try
        {
            Task run = new AcpServer(engine, usageInChat: false, console.Input, console.Output)
                .RunAsync(stopping.Token);

            // Open a session, send a prompt, and stop the host once the model has it.
            console.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
            await console.LinesAsync(1);
            console.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
            var lines = await console.LinesAsync(2);
            string session = JsonDocument.Parse(lines[1]).RootElement.GetProperty("result").GetProperty("sessionId")
                .GetString()!;
            console.Send(
                $$$"""{"jsonrpc":"2.0","id":{{{PromptId}}},"method":"session/prompt","params":{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"hello"}]}}""");
            await model.Asked.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await stopping.CancelAsync();
            await run.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.That(console.Output.Lines.Select(Reply).OfType<string>(), Does.Contain("cancelled"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The prompt's stop reason, when the line is the prompt's reply.</summary>
    private static string? Reply(string line)
    {
        var root = JsonDocument.Parse(line).RootElement;
        bool isThePrompts = root.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number &&
                            id.GetInt32() == PromptId;
        if (!isThePrompts || !root.TryGetProperty("result", out var result)) return null;
        return result.TryGetProperty("stopReason", out var reason) ? reason.GetString() : null;
    }

    /// <summary>
    /// A model that says when it is asked, then waits until the stop cancels it, as a slow one would.
    /// </summary>
    private sealed class ModelThatWaitsForTheStop : IChatClient
    {
        public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Asked.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("never reached");
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken cancellationToken = default)
        {
            Asked.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            yield break;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
