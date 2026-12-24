using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Cli.Tests.Hosting;

/// <summary>
/// The part puts the chat's reader in as the program is composed, so a reader the program puts in after that stands in
/// front of it. It is there once, however often it is named, and never in front of a program's own.
/// </summary>
[NonParallelizable]
public class ChatLinesPartTests
{
    /// <summary>What the chat's warning opens with.</summary>
    private const string PassedBy = "[WARN] A line of this chat didn't come through the reader that ChatLines()";

    /// <summary>The terminals on which no chat in colour opens.</summary>
    private static readonly Dictionary<string, TerminalFacts> Plain = new()
    {
        ["NO_COLOR"] = Terminals.Rich with { IsColourRefused = true },
        ["input from a file"] = Terminals.Rich with { IsInputTerminal = false },
        ["output to a file"] = Terminals.Rich with { IsOutputTerminal = false },
        ["a single prompt"] = Terminals.Rich with { IsChat = false }
    };

    /// <summary>The names of those terminals, for a test each.</summary>
    private static IEnumerable<string> Names => Plain.Keys;

    /// <summary>The test run's own input.</summary>
    private TextReader _before = null!;

    /// <summary>Keeps the test run's own input.</summary>
    [SetUp]
    public void KeepInput() => _before = Console.In;

    /// <summary>Puts it back.</summary>
    [TearDown]
    public void PutInputBack() => Console.SetIn(_before);

    /// <summary>
    /// The reader is in by the time the program goes on, in whatever order it names its parts, so what the program puts
    /// in next wraps it.
    /// </summary>
    [Test]
    public void ThePart_PutsTheReaderIn_AsTheProgramIsComposed([Values] bool isNamedFirst)
    {
        var builder = Host.CreateApplicationBuilder();

        builder.AddLouisAgent(agent => _ = isNamedFirst ? agent.ChatLines().Console() : agent.Console().ChatLines());

        Assert.Multiple(() =>
        {
            Assert.That(Console.In, Is.Not.SameAs(_before));
            Assert.That(CountReaders(builder), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// Named twice, or by a second host of the same program, it is still there once, and a reader the program has put
    /// in front since then stays in front.
    /// </summary>
    [Test]
    public void NamedAgain_ItIsPutInOnce([Values] bool hasOwnReader)
    {
        var first = Host.CreateApplicationBuilder();
        first.AddLouisAgent(agent => agent.ChatLines().ChatLines());
        if (hasOwnReader) Console.SetIn(new KeepingReader(Console.In));
        var input = Console.In;

        var second = Host.CreateApplicationBuilder();
        second.AddLouisAgent(agent => agent.ChatLines());

        Assert.Multiple(() =>
        {
            Assert.That(Console.In, Is.SameAs(input));
            Assert.That(CountReaders(first), Is.EqualTo(1));
            Assert.That(CountReaders(second), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// Every host has lines of its own, once, however often the part is named, so what one program shows can't come up
    /// in the chat of another. Without the part there are none to ask for.
    /// </summary>
    [Test]
    public void EachHost_HasLinesOfItsOwn()
    {
        var first = Host.CreateApplicationBuilder();
        first.AddLouisAgent(agent => agent.ChatLines().ChatLines());
        var second = Host.CreateApplicationBuilder();
        second.AddLouisAgent(agent => agent.ChatLines());
        var without = Host.CreateApplicationBuilder();
        without.AddLouisAgent(agent => agent.Console());

        Assert.Multiple(() =>
        {
            Assert.That(LinesOf(first), Has.Length.EqualTo(1));
            Assert.That(LinesOf(second), Has.Length.EqualTo(1).And.Not.EqualTo(LinesOf(first)));
            Assert.That(LinesOf(without), Is.Empty);
        });
    }

    /// <summary>Where the console's own reader has been put back, the next host puts the chat's in again.</summary>
    [Test]
    public void OnceTheOldReaderIsBack_ANewHost_PutsItInAgain()
    {
        Host.CreateApplicationBuilder().AddLouisAgent(agent => agent.ChatLines());
        Console.SetIn(_before);

        Host.CreateApplicationBuilder().AddLouisAgent(agent => agent.ChatLines());

        Assert.That(Console.In, Is.Not.SameAs(_before));
    }

    /// <summary>
    /// A reader that is there already is left alone, whatever kind it is. In front of it the chat's would take the
    /// lines the program's is there to see, such as a yes it means to refuse.
    /// </summary>
    [Test]
    public void AProgramsReaderThatIsThereAlready_StaysTheOnlyOne([Values] bool isAStream)
    {
        Console.SetIn(isAStream ? new KeepingStreamReader() : new KeepingReader(_before));
        var own = Console.In;

        Host.CreateApplicationBuilder().AddLouisAgent(agent => agent.ChatLines());

        Assert.That(Console.In, Is.SameAs(own));
    }

    /// <summary>
    /// A program can shut its input off with .NET's own empty reader, so that nothing is ever read. That stays so, and
    /// no key is taken in its place.
    /// </summary>
    [Test]
    public void AnInputThatIsShutOff_StaysShutOff()
    {
        Console.SetIn(StreamReader.Null);
        var shut = Console.In;

        Host.CreateApplicationBuilder().AddLouisAgent(agent => agent.ChatLines());

        Assert.That(Console.In, Is.SameAs(shut));
    }

    /// <summary>A program that doesn't name the part keeps the input it had.</summary>
    [Test]
    public void WithoutThePart_TheInputIsLeftAlone()
    {
        var builder = Host.CreateApplicationBuilder();

        builder.AddLouisAgent(agent => agent.Console());

        Assert.Multiple(() =>
        {
            Assert.That(Console.In, Is.SameAs(_before));
            Assert.That(CountReaders(builder), Is.Zero);
        });
    }

    /// <summary>
    /// The input as a program finds it is seen to be .NET's own. Were it not, the part would do nothing in any program.
    /// </summary>
    [Test]
    public void TheInputAsItIsFound_IsNetsOwn() => Assert.That(KeyboardLines.IsNetsOwn(_before), Is.True,
        "This run has no input at all, or .NET's console has changed: see KeyboardLines.IsNetsOwn and Console.In");

    /// <summary>
    /// A program that puts its own reader in first keeps every line of the chat, and the log says once why nothing
    /// comes above what is typed.
    /// </summary>
    [Test]
    public async Task ThePartNamedTooLate_LeavesTheProgramItsLines_AndTheChatWarnsOnce()
    {
        KeepingReader? own = null;
        var program = new TerminalProgram("hello", "again", "exit")
        {
            NamesThePartTooLate = true,
            OwnReader = input => own = new KeepingReader(input)
        };

        // Its log goes to a file, so it can be read apart from the screen.
        await program.RunAsync(host => RunAsync(host, Terminals.Rich with { IsErrorTerminal = false }));

        Assert.Multiple(() =>
        {
            Assert.That(own!.Given, Is.EqualTo(new[] { "hello", "again", "exit" }));
            Assert.That(program.Errors.Split(PassedBy), Has.Length.EqualTo(2), "the warning, once");
        });
    }

    /// <summary>
    /// The chat the host opens takes the keys itself, and the program's own reader has each line of it before the chat.
    /// </summary>
    [Test]
    public async Task OnATerminalWithColour_TheProgramsReader_HasEachTypedLine()
    {
        using var keys = new FakeKeys();
        KeepingReader? own = null;
        var program = new TerminalProgram("never read")
        {
            Keys = keys,
            OwnReader = input => own = new KeepingReader(input)
        };
        keys.Press("hello\rexit\r");

        await program.RunAsync(host => RunAsync(host, Terminals.Rich with { IsErrorTerminal = false }));

        Assert.Multiple(() =>
        {
            Assert.That(own!.Given, Is.EqualTo(new[] { "hello", "exit" }));
            Assert.That(program.Errors, Does.Not.Contain(PassedBy));
            Assert.That(program.Model.Requests, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// Anywhere else the lines are the console's own, no key is taken, and the program's reader has them as ever.
    /// </summary>
    [Test]
    public async Task WhereNoChatInColourOpens_TheLinesAreTheConsolesOwn([ValueSource(nameof(Names))] string terminal)
    {
        using var keys = new FakeKeys();
        KeepingReader? own = null;
        var program = new TerminalProgram("hello", "exit")
        {
            Keys = keys,
            OwnReader = input => own = new KeepingReader(input)
        };

        await program.RunAsync(host => RunAsync(host, Plain[terminal]));

        Assert.Multiple(() =>
        {
            Assert.That(own!.Given, Is.EqualTo(new[] { "hello", "exit" }));
            Assert.That(keys.Asked, Is.Zero);
        });
    }

    /// <summary>Runs the program's chat on this terminal, and fails the test when it never ends.</summary>
    private static Task RunAsync(IHost host, TerminalFacts facts)
    {
        var running = Task.Run(() => CliHost.RunCliAsync(host, [], [], opening: null, look: null, facts));
        return running.WaitAsync(FakeKeys.Patience);
    }

    /// <summary>How many of the chat's readers a program has registered.</summary>
    private static int CountReaders(IHostApplicationBuilder builder) =>
        builder.Services.Count(service => service.ServiceType == typeof(KeyboardLines));

    /// <summary>What a program can ask its host for to show lines of its own.</summary>
    private static ChatLines[] LinesOf(IHostApplicationBuilder builder) =>
    [
        .. builder.Services.Where(service => service.ServiceType == typeof(ChatLines))
            .Select(service => (ChatLines)service.ImplementationInstance!)
    ];

    /// <summary>A program's reader that keeps every line it hands on.</summary>
    private sealed class KeepingReader(TextReader input) : TextReader
    {
        /// <summary>The lines, in order.</summary>
        public List<string?> Given { get; } = [];

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            Given.Add(input.ReadLine());
            return Given[^1];
        }
    }

    /// <summary>A program's reader that is a stream reader on the console, as .NET's own is.</summary>
    private sealed class KeepingStreamReader() : StreamReader(Console.OpenStandardInput());
}
