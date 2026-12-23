using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Replies;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests.Replies;

/// <summary>
/// A stop and the end of a reply can come together. Whichever is first counts: the stop never breaks the program, and
/// it never says it stopped a reply that had already ended.
/// </summary>
public class RunningReplyTests
{
    /// <summary>What the model answers.</summary>
    private const string Answer = "Melktert";

    /// <summary>What a model that fails says went wrong.</summary>
    private const string Fault = "The oven is broken.";

    /// <summary>
    /// Ctrl+C has found the reply and the reply ends before the stop reaches it. Nothing was stopped, so it says so,
    /// and the chat goes on to the next message.
    /// </summary>
    [Test]
    public async Task AStopThatFoundTheReply_AndComesAfterItsEnd_StopsNothing()
    {
        ConsoleChat? chat = null;
        RunningReply? found = null;
        bool stopped = true;
        Exception? thrown = null;
        var output = new StringWriter();
        var input = new LinesWithAct("hello", "hello again", "exit") { ActAt = 2 };
        input.Act = () => thrown = Catch(() => stopped = found!.TryStop());
        var model = new FakeChatClient(_ =>
        {
            found = chat!.Reply;
            return Says(Answer);
        }, _ => Says(Answer));
        chat = new ConsoleChat(Engine(model), input, output);

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(thrown, Is.Null);
            Assert.That(stopped, Is.False);
            Assert.That(output.ToString(), Does.Not.Contain(MessageText.Format(CliUserText.Stopped)));
            Assert.That(model.Requests, Has.Count.EqualTo(2), "the next message has its reply");
        });
    }

    /// <summary>
    /// A stop that comes after the last word but before the reply has ended counts, so the person reads that it did.
    /// </summary>
    [Test]
    public async Task AStopAfterTheLastWord_BeforeTheEnd_IsSaid()
    {
        ConsoleChat? chat = null;
        bool stopped = false;
        var output = new WriterWithAct(Answer);
        output.Act = () => stopped = chat!.TryStopReply();
        chat = new ConsoleChat(Engine(new FakeChatClient(_ => Says(Answer))), new StringReader("hello\nexit\n"), output);

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stopped, Is.True);
            Assert.That(output.Written, Does.Contain(MessageText.Format(CliUserText.Stopped)));
        });
    }

    /// <summary>A reply that failed has ended, so a stop while its error is being shown stops nothing.</summary>
    [Test]
    public async Task AStopWhileTheErrorIsShown_StopsNothing()
    {
        ConsoleChat? chat = null;
        bool stopped = true;
        var output = new WriterWithAct(Fault);
        output.Act = () => stopped = chat!.TryStopReply();
        var model = new FakeChatClient(_ => throw new InvalidOperationException(Fault));
        chat = new ConsoleChat(Engine(model), new StringReader("hello\nexit\n"), output);

        await chat.RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(output.Written, Does.Contain(Fault));
            Assert.That(stopped, Is.False);
        });
    }

    /// <summary>
    /// What a stop sets off runs apart from the thread that asked for it, so the Ctrl+C handler never waits on the
    /// chat, nor runs a piece of it.
    /// </summary>
    [Test]
    public async Task WhatAStopSetsOff_NeverRunsInsideIt()
    {
        var reply = new RunningReply(CancellationToken.None);
        int asker = 0;
        bool ran = false, ranInside = false;
        reply.Token.Register(() =>
        {
            ran = true;
            ranInside = Volatile.Read(ref asker) == Environment.CurrentManagedThreadId;
        });

        Volatile.Write(ref asker, Environment.CurrentManagedThreadId);
        bool stopped = reply.TryStop();
        Volatile.Write(ref asker, 0);
        await reply.DisposeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stopped, Is.True);
            Assert.That(ran, Is.True, "the reply's work was told to stop");
            Assert.That(ranInside, Is.False);
        });
    }

    /// <summary>
    /// A reply is let go only once all its work was told to stop, however often it was asked: let go earlier, .NET would
    /// forget to tell the rest.
    /// </summary>
    [Test]
    public async Task AReplyBeingStopped_IsLetGo_OnlyOnceItsWorkWasTold()
    {
        var reply = new RunningReply(CancellationToken.None);
        var beingTold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var mayGoOn = new ManualResetEventSlim();
        reply.Token.Register(() =>
        {
            beingTold.SetResult();
            mayGoOn.Wait();
        });

        // The work is in the middle of being told when the reply is let go.
        var stop = Task.Run(reply.TryStop);
        await beingTold.Task;
        bool stoppedAgain = reply.TryStop();
        var letGo = reply.DisposeAsync().AsTask();
        bool wasEarly = letGo.IsCompleted;
        mayGoOn.Set();
        await letGo;

        Assert.Multiple(() =>
        {
            Assert.That(wasEarly, Is.False);
            Assert.That(async () => await stop, Is.True);
            Assert.That(stoppedAgain, Is.True, "pressed twice, it is still being stopped");
        });
    }

    /// <summary>Work that breaks on being told to stop breaks neither the stop nor the chat after it.</summary>
    [Test]
    public void WorkThatBreaksOnAStop_BreaksNothingElse()
    {
        var reply = new RunningReply(CancellationToken.None);
        reply.Token.Register(() => throw new InvalidOperationException(Fault));

        Assert.Multiple(() =>
        {
            Assert.That(() => reply.TryStop(), Throws.Nothing);
            Assert.That(async () => await reply.DisposeAsync(), Throws.Nothing);
        });
    }

    /// <summary>What the call throws; none when it goes well.</summary>
    private static Exception? Catch(Action call)
    {
        try
        {
            call();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    /// <summary>A reply in words.</summary>
    private static ChatResponse Says(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>An engine on this model, with no tools.</summary>
    private static AgentEngine Engine(IChatClient model) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>Hands out the lines, and does something while one of them is being read.</summary>
    private sealed class LinesWithAct(params string[] lines) : TextReader
    {
        /// <summary>How many lines were asked for.</summary>
        private int _read;

        /// <summary>The read it does it at, counted from one.</summary>
        public required int ActAt { get; init; }

        /// <summary>What it does.</summary>
        public Action Act { get; set; } = () => { };

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            if (++_read == ActAt) Act();
            return _read <= lines.Length ? lines[_read - 1] : null;
        }
    }

    /// <summary>A terminal at which something happens once, as soon as these words stand on it.</summary>
    private sealed class WriterWithAct(string words) : TextWriter
    {
        /// <summary>What was written so far.</summary>
        private readonly StringBuilder _written = new();

        /// <summary>It has happened.</summary>
        private bool _hasActed;

        /// <summary>What happens.</summary>
        public Action Act { get; set; } = () => { };

        /// <summary>All that was written.</summary>
        public string Written => _written.ToString();

        /// <inheritdoc/>
        public override Encoding Encoding => Encoding.Unicode;

        /// <inheritdoc/>
        public override void Write(char value)
        {
            _written.Append(value);
            if (_hasActed || !Written.Contains(words)) return;
            _hasActed = true;
            Act();
        }
    }
}
