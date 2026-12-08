using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// The CLI's chat honours the host's stop. It ends before its next prompt once the host is stopping, never reads
/// another line, and a single prompt the stop cancels ends cleanly, said as stopped, so the host still stops and is
/// disposed rather than the process ending on an error.
/// </summary>
public class ConsoleChatTests
{
    /// <summary>What the model answers when it is let finish: a word no banner or prompt of the chat holds.</summary>
    private const string Answer = "Melktert";

    /// <summary>A chat whose host is already stopping ends before its first prompt, reading nothing.</summary>
    [Test]
    public async Task AChatOnAStoppingHost_EndsBeforeItsPrompt()
    {
        var input = new StringReader("hello\n");
        var output = new StringWriter();

        await new ConsoleChat(Engine(), input, output).RunAsync(new CancellationToken(canceled: true));

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Not.Contain(MessageText.Format(CliUserText.YouPrompt)));
            Assert.That(input.ReadLine(), Is.EqualTo("hello"), "the line was never read");
        });
    }

    /// <summary>A stop between turns ends the chat before it reads the next line.</summary>
    [Test]
    public async Task AStopBetweenTurns_EndsTheChat_BeforeTheNextLine()
    {
        using var stopping = new CancellationTokenSource();
        var input = new StopAfterFirstLine(stopping, "   ", "never read");

        await new ConsoleChat(Engine(), input, new StringWriter()).RunAsync(stopping.Token);

        Assert.That(input.LinesRead, Is.EqualTo(1));
    }

    /// <summary>
    /// A reply the stop catches is cancelled with it: the reply's own token is joined to the host's, so the model
    /// stops, the chat says so, and the loop ends.
    /// </summary>
    [Test]
    public async Task AReplyTheStopCatches_IsCancelled_SaidAsStopped()
    {
        using var stopping = new CancellationTokenSource();
        var output = new StringWriter();
        var input = new StopAfterFirstLine(stopping, "hello", "never read");

        await new ConsoleChat(Engine(), input, output).RunAsync(stopping.Token);

        Assert.Multiple(() =>
        {
            Assert.That(output.ToString(), Does.Contain(MessageText.Format(CliUserText.Stopped)));
            Assert.That(output.ToString(), Does.Not.Contain(Answer), "the model never answered");
            Assert.That(input.LinesRead, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A single prompt the host's stop cancels ends cleanly, said as stopped: it never reaches the error path, which
    /// ends the process before the host can stop.
    /// </summary>
    [Test]
    public async Task ASinglePromptTheStopCancels_EndsCleanly_SaidAsStopped()
    {
        var output = new StringWriter();

        await new ConsoleChat(Engine(), new StringReader(""), output)
            .RunSinglePromptAsync("hello", new CancellationToken(canceled: true));

        Assert.That(output.ToString(), Does.Contain(MessageText.Format(CliUserText.Stopped)));
    }

    /// <summary>An engine on a model that honours its cancellation, as a real one's client does.</summary>
    private static AgentEngine Engine() =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new CancellableModel(), TestPaths.Agent(),
            new EngineLimits()).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>
    /// A model that stops with the cancellation it is handed, and otherwise answers <see cref="Answer"/>.
    /// </summary>
    private sealed class CancellableModel : IChatClient
    {
        /// <summary>Stops on a cancellation, else answers.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Answer)));
        }

        /// <summary>Stops on a cancellation, else streams the answer as one update.</summary>
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, Answer);
        }

        /// <summary>No services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>Hands out lines, and cancels the stop once the first one has been read.</summary>
    private sealed class StopAfterFirstLine(CancellationTokenSource stopping, params string[] lines) : TextReader
    {
        /// <summary>How many lines were handed out.</summary>
        public int LinesRead { get; private set; }

        /// <summary>The next line, and the stop cancelled; none once the lines run out.</summary>
        public override string? ReadLine()
        {
            if (LinesRead >= lines.Length) return null;
            string line = lines[LinesRead++];
            stopping.Cancel();
            return line;
        }
    }
}
