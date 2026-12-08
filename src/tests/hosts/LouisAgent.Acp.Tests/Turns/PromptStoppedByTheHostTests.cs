using System.Text.Json;
using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Tests.Turns;

/// <summary>
/// A prompt the host's stop catches mid-turn still gets its answer, a "cancelled" stop reason, so Rider is told how its
/// request ended rather than left waiting on a closed pipe.
/// </summary>
public class PromptStoppedByTheHostTests
{
    /// <summary>The prompt's request id in the script below.</summary>
    private const int PromptId = 3;

    /// <summary>How long the model takes to unwind once it is cancelled, as a real one's client may.</summary>
    private static readonly TimeSpan Unwinding = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// A stop while the model is thinking ends the prompt with a cancelled reply, and the server's run ends normally,
    /// only once every request it started has answered. The server is waiting on a read no token can end, as
    /// it is on stdin, so it must stop waiting for that read without skipping its join.
    /// </summary>
    [Test]
    public async Task APromptTheStopCatchesMidTurn_IsAnsweredCancelled()
    {
        var model = new ModelThatWaitsForTheStop();
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var console = new ScriptedConsole();
        using var input = new ReaderThatIgnoresTheStop();
        using var stopping = new CancellationTokenSource();
        string folder = Directory.CreateTempSubdirectory("acp-stop-").FullName.Replace('\\', '/');
        try
        {
            // Started off this thread, as the host starts its run: a read of stdin blocks the thread that makes it.
            var server = new AcpServer(engine, new AcpLimits(), usageInChat: false, input, console.Output);
            var run = Task.Run(() => server.RunAsync(stopping.Token));

            // Open a session, send a prompt, and stop the host once the model has it and the server waits to read.
            input.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
            await console.LinesAsync(1);
            input.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
            var lines = await console.LinesAsync(2);
            string session = JsonDocument.Parse(lines[1]).RootElement.GetProperty("result").GetProperty("sessionId")
                .GetString()!;
            input.Send(
                $$$"""{"jsonrpc":"2.0","id":{{{PromptId}}},"method":"session/prompt","params":{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"hello"}]}}""");
            await model.Asked.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await input.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await stopping.CancelAsync();
            await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(10)));
            var repliesWhenTheRunEnded = console.Output.Lines.Select(Reply).OfType<string>().ToList();

            Assert.Multiple(() =>
            {
                Assert.That(run.Status, Is.EqualTo(TaskStatus.RanToCompletion), "the stop is a normal end of the run");
                Assert.That(repliesWhenTheRunEnded, Does.Contain("cancelled"), "the run waited for the prompt's reply");
            });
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
    /// Rider's side of the pipe, read the way <c>Console.In</c> is: every read, the asynchronous ones too, blocks on
    /// the calling thread until a line comes, and no token can end it, as .NET's SyncTextReader does. It says when the
    /// server is waiting for the line after the prompt, and disposing it lets a read left waiting go.
    /// </summary>
    private sealed class ReaderThatIgnoresTheStop : TextReader
    {
        /// <summary>The lines the test sends before the stop: initialize, session/new and the prompt.</summary>
        private const int LinesBeforeTheStop = 3;

        private readonly Queue<string?> _lines = [];
        private readonly SemaphoreSlim _sent = new(0);
        private int _read;

        /// <summary>Done once the server waits for a line after the prompt.</summary>
        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Hands the server a line, or the end of the input when it is none.</summary>
        public void Send(string? line)
        {
            lock (_lines) _lines.Enqueue(line);
            _sent.Release();
        }

        /// <summary>Waits, however long, for the next line, as stdin's read does.</summary>
        public override string? ReadLine()
        {
            if (Interlocked.Increment(ref _read) > LinesBeforeTheStop) Waiting.TrySetResult();
            _sent.Wait();
            lock (_lines) return _lines.Dequeue();
        }

        /// <summary>Checks the token once, then reads on the calling thread, as .NET's SyncTextReader does.</summary>
        public override ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken) =>
            cancellationToken.IsCancellationRequested
                ? ValueTask.FromCanceled<string?>(cancellationToken)
                : new ValueTask<string?>(ReadLine());

        /// <summary>Ends the input, so a read left waiting returns, as stdin's does when its pipe closes.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing) Send(null);
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A model that says when it is asked, waits until the stop cancels it, as a slow one would, and then takes a
    /// moment to unwind before it gives up.
    /// </summary>
    private sealed class ModelThatWaitsForTheStop : IChatClient
    {
        /// <summary>Done once the server's prompt reaches the model.</summary>
        public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Never answers: waits for the stop, then ends with it.</summary>
        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            await WaitForTheStopAsync(cancellationToken);
            throw new InvalidOperationException("never reached");
        }

        /// <summary>Streams nothing: waits for the stop, then ends with it.</summary>
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken cancellationToken = default)
        {
            await WaitForTheStopAsync(cancellationToken);
            yield break;
        }

        /// <summary>Says it was asked, waits for the cancellation, unwinds, then ends with it.</summary>
        private async Task WaitForTheStopAsync(CancellationToken cancellationToken)
        {
            Asked.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default);
            await Task.Delay(Unwinding, CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>Offers no services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }
}
