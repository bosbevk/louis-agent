using System.Text;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Tests.Paying;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests.Replies;

/// <summary>
/// Everything a scripted chat writes, to the letter, so moving code around in the chat can't change what a person or a
/// script reads.
/// </summary>
[NonParallelizable]
public class TranscriptTests
{
    /// <summary>A blank line or a line break the chat writes as the machine ends its lines.</summary>
    private static readonly string Nl = Environment.NewLine;

    /// <summary>
    /// A chat that thinks, answers, calls tools, is asked about a call, runs a command, fails and is stopped writes
    /// the same stdout and stderr as ever.
    /// </summary>
    [Test]
    public async Task AScriptedChat_WritesTheSameScreen()
    {
        var screen = new StringWriter();
        var errors = new StringWriter();
        ConsoleChat? chat = null;
        var engine = Engine(
            // A reply that thinks without ending its line, answers, and calls two tools.
            _ => Reply(Thinking("Let me think"), Says("Hi."), Call("ReadNote"), Call("Jam")),
            _ => Reply(Thinking("Both are back.\n"), Says("Done with the note.\n")),
            // Thinking that stops mid-line just before a question.
            _ => Reply(Thinking("I should pay"), Pay()),
            _ => Reply(Says("Not paid.")),
            // A reply that fails, and one that is stopped, each after a request that was made.
            _ => Reply(Call("ReadNote")),
            _ => throw new InvalidOperationException("no model"),
            _ => Reply(Call("ReadNote")),
            _ =>
            {
                chat!.TryStopReply();
                throw new OperationCanceledException();
            });
        chat = new ConsoleChat(engine,
            new StringReader("hello\npay\nn\n\n/usage\nfail\nstop\nexit\n"), screen)
        { Opening = "Opening\u001B!\n" };

        await CaptureErrorsAsync(errors, () => chat.RunAsync());

        // A line the chat ends as the machine does is {Nl}; a \n is one it writes itself.
        string expected = string.Concat(
            $"=== Louis Agent CLI ==={Nl}",
            $"Type 'exit' to quit; Ctrl+C stops a reply; /usage shows this session's tokens and cost;{Nl}",
            $"/skills [<Name>], /approve <Name> <Hash>, /reject <Name> manage the skills the agent makes\n{Nl}",
            $"Opening\\u001B!{Nl}{Nl}",
            $"You: \nAssistant: Let me think\n\nHi.{Nl}",
            $"  > ReadNote {Nl}  > Jam {Nl}",
            $"    done: first line{Nl}    failed: Error: Function failed. Exception: jammed{Nl}",
            $"Both are back.\n\nDone with the note.\n\n{Nl}",
            $"You: \nAssistant: I should pay{Nl}",
            "  ? Run Pay amount=5? [y] yes, [a] yes for this chat, [n] no: ",
            $"  > Pay amount=5{Nl}",
            "    done: Tool call invocation rejected. The person said no to this call, so it was not run. ",
            $"Tell them, and don't make it again unless they ask.{Nl}",
            $"Not paid.\n{Nl}",
            "You: You: \n",
            "Session usage: 4 requests · 0 tokens · price unknown\n",
            "- turn: 4 requests · 0 tokens · price unknown\n",
            "- tokens: 0 input · 0 cache write · 0 cache read · 0 output\n",
            $"- price unknown for 4 requests: the model isn't in the price table\n{Nl}",
            $"You: \nAssistant:   > ReadNote {Nl}    done: first line{Nl}\nError: no model\n{Nl}",
            $"You: \nAssistant:   > ReadNote {Nl}    done: first line{Nl}\n[stopped]\n{Nl}",
            "You: ");
        // Hello, the question, the failed reply and the stopped one, each with its usage and a blank line.
        const string Priced = "0 tokens · price unknown · session price unknown";
        string usage = string.Concat(
            $"turn: 2 requests · {Priced}{Nl}{Nl}",
            $"turn: 2 requests · {Priced}{Nl}{Nl}",
            $"turn: 1 request · {Priced}{Nl}{Nl}",
            $"turn: 2 requests · {Priced}{Nl}{Nl}");

        Assert.Multiple(() =>
        {
            Assert.That(screen.ToString(), Is.EqualTo(expected));
            Assert.That(WithoutLog(errors), Is.EqualTo(usage));
        });
    }

    /// <summary>A single prompt writes its opening to stderr and its reply to stdout, as ever.</summary>
    [Test]
    public async Task ASinglePrompt_WritesTheSameStreams()
    {
        var screen = new StringWriter();
        var errors = new StringWriter();
        var engine = Engine(
            _ => Reply(Thinking("Let me think"), Says("Hi."), Call("ReadNote")),
            _ => Reply(Says("Done.")));
        var chat = new ConsoleChat(engine, new StringReader(""), screen) { Opening = "Opening\u001B!\n" };

        await CaptureErrorsAsync(errors, () => chat.RunSinglePromptAsync("hello"));

        Assert.Multiple(() =>
        {
            Assert.That(screen.ToString(), Is.EqualTo(
                $"Let me think\n\nHi.{Nl}  > ReadNote {Nl}    done: first line{Nl}Done.{Nl}"));
            Assert.That(WithoutLog(errors), Is.EqualTo(
                $"Opening\\u001B!{Nl}{Nl}turn: 2 requests · 0 tokens · price unknown{Nl}{Nl}"));
        });
    }

    /// <summary>What went to stderr without core's log lines, which carry how long each call took.</summary>
    private static string WithoutLog(StringWriter errors) => string.Join(Nl,
        errors.ToString().Split(Nl).Where(line => !line.StartsWith("[TOOL]", StringComparison.Ordinal)));

    /// <summary>Runs with stderr kept, and puts the real one back.</summary>
    private static async Task CaptureErrorsAsync(StringWriter errors, Func<Task> run)
    {
        var original = Console.Error;
        Console.SetError(errors);
        try
        {
            await run();
        }
        finally
        {
            Console.SetError(original);
        }
    }

    /// <summary>An engine that asks before anything destructive and records what each request used.</summary>
    private static AgentEngine Engine(params Func<IList<ChatMessage>, ChatResponse>[] replies) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies), TestPaths.Agent(),
                new EngineLimits())
            .WithToolsets([new DeskTools(), new PayTools()]).WithApprovals(AskBeforeDestructive.Instance)
            .WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>One reply of the model's.</summary>
    private static ChatResponse Reply(params AIContent[] contents) =>
        new(new ChatMessage(ChatRole.Assistant, contents));

    /// <summary>A piece of thinking.</summary>
    private static AIContent Thinking(string text) => new TextReasoningContent(text);

    /// <summary>A piece of the answer.</summary>
    private static AIContent Says(string text) => new TextContent(text);

    /// <summary>A call with an id of its own and no arguments.</summary>
    private static AIContent Call(string tool) => new FunctionCallContent($"{Guid.NewGuid():N}", tool);

    /// <summary>A call to pay 5, which the person is asked about.</summary>
    private static AIContent Pay() => new FunctionCallContent($"{Guid.NewGuid():N}", nameof(PayTools.Pay),
        new Dictionary<string, object?> { ["amount"] = 5 });

    /// <summary>Two tools that only read, so nobody is asked about them.</summary>
    private sealed class DeskTools
    {
        /// <summary>Reads a note of two lines.</summary>
        [Description("Reads the note.")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string ReadNote() => "first line\nsecond line";

        /// <summary>Always fails.</summary>
        [Description("Opens the drawer.")]
        [ToolEffect(ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string Jam() => throw new InvalidOperationException("jammed");
    }
}
