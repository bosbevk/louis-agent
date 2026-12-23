using LouisAgent.Abstractions.Tools;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Live;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Time;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live.Waiting;

/// <summary>
/// A chat in colour whose model and tool take long, on a clock they move themselves. So what stands on the screen in
/// the middle of a wait is known for certain.
/// </summary>
internal sealed class SlowChat : IDisposable
{
    /// <summary>What shows first while the model is at work.</summary>
    public const string Thinking = "⠋ Thinking";

    /// <summary>Opens a screen of 80 cells whose time stands still.</summary>
    public SlowChat() => (Terminal, Screen) = Open(80);

    /// <summary>What the person looks at.</summary>
    public FakeTerminal Terminal { get; }

    /// <summary>What the chat is shown on.</summary>
    public RichScreen Screen { get; }

    /// <summary>Moved by the test, the model and the tool alone.</summary>
    public WatchedClock Clock { get; } = new();

    /// <summary>The rows in the middle of each long wait.</summary>
    public List<IReadOnlyList<string>> Waits { get; } = [];

    /// <summary>The amounts paid.</summary>
    public List<int> Paid { get; } = [];

    /// <summary>The row that turned in the middle of each long wait.</summary>
    public IEnumerable<string> LastRows => Waits.Select(wait => wait[^1]);

    /// <summary>A piece of the model's answer.</summary>
    public static ChatResponseUpdate Says(string text) => new(ChatRole.Assistant, text);

    /// <summary>A call to pay the amount, which the person is asked about.</summary>
    public static FunctionCallContent Pay(int amount) => new($"{Guid.NewGuid():N}", nameof(SlowTools.Pay),
        new Dictionary<string, object?> { ["amount"] = amount });

    /// <summary>One more rich screen, this wide, on the same clock.</summary>
    public (FakeTerminal Terminal, RichScreen Screen) Open(int width)
    {
        var terminal = new FakeTerminal(width, erasesRows: true);
        return (terminal, new RichScreen(new RichConsole(terminal, width), Clock));
    }

    /// <summary>Has the wait last until something shows, and keeps the rows of that moment.</summary>
    public void WaitLong()
    {
        Clock.Advance(WaitingLine.Delay);
        Waits.Add(Terminal.ReadRows());
    }

    /// <summary>A reply of the model's that takes long to come.</summary>
    public ChatResponse Wait(AIContent content)
    {
        WaitLong();
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, [content]));
    }

    /// <summary>The chat itself, with a slow paying tool and a model that gives these replies in turn.</summary>
    public ConsoleChat Start(Typing person, params Func<IList<ChatMessage>, ChatResponse>[] replies)
    {
        var tools = new SlowTools(amount =>
        {
            WaitLong();
            Paid.Add(amount);
        });
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(replies),
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(InMemoryAuditSink.Shared).Build();
        return new ConsoleChat(engine, Screen, person, new HurriedClock());
    }

    /// <summary>Closes the screen.</summary>
    public void Dispose()
    {
        Screen.Dispose();
        Terminal.Dispose();
    }

    /// <summary>Someone who types these lines, after which the input ends. Nothing they type shows.</summary>
    internal sealed class Typing(params string[] lines) : TextReader
    {
        /// <summary>How many lines were asked for.</summary>
        private int _reads;

        /// <summary>Happens as each line is asked for, by its number, the first being one.</summary>
        public Action<int> Reading { get; set; } = _ => { };

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            Reading(++_reads);
            return _reads <= lines.Length ? lines[_reads - 1] : null;
        }
    }

    /// <summary>A destructive tool that takes its time, and does all its work before it gives anything back.</summary>
    private sealed class SlowTools(Action<int> work)
    {
        /// <summary>Pays the amount.</summary>
        [Description("Pays an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay([Description("The amount.")] int amount)
        {
            work(amount);
            return $"paid {amount}";
        }
    }
}
