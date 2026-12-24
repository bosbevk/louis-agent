using System.Text;
using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Rich.Typing;
using LouisAgent.Cli.Tests.Terminal.Keys;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Cli.Tests.Hosting;

/// <summary>
/// A program on the terminal's host, composed the way a real one is, with a model that follows a script, a person who
/// types these lines, and a screen the test can read afterwards.
/// </summary>
/// <param name="typed">What the person types, a line each; the input ends after the last.</param>
internal sealed class TerminalProgram(params string[] typed)
{
    /// <summary>What the model answers, every time.</summary>
    public const string Answer = "Melktert";

    /// <summary>The name its settings pick the model by.</summary>
    private const string Scripted = "scripted";

    /// <summary>All that was written, in the order the person saw it.</summary>
    private readonly StringWriter _screen = new();

    /// <summary>What was written to stdout alone.</summary>
    private readonly StringWriter _output = new();

    /// <summary>What was written to stderr alone.</summary>
    private readonly StringWriter _errors = new();

    /// <summary>What happened to the host, in order.</summary>
    private readonly HostSteps _steps = new();

    /// <summary>The model, with every request it was sent.</summary>
    public FakeChatClient Model { get; init; } = new([.. Enumerable.Repeat(SayAnswer, 5)]);

    /// <summary>Its <c>Agent:ConsoleLog</c>; with none it sets nothing.</summary>
    public string? ConsoleLog { get; init; }

    /// <summary>
    /// Has the chat read the keys itself, from a keyboard of the test's; none in a program that doesn't ask for that.
    /// It stands in for the one the part puts in, which reads the real keyboard.
    /// </summary>
    public FakeKeys? Keys { get; init; }

    /// <summary>The reader the program puts in front of the input once its host is composed.</summary>
    public Func<TextReader, TextReader> OwnReader { get; init; } = input => input;

    /// <summary>
    /// The program names the real part, and only after its own reader is in, which is the wrong way round.
    /// </summary>
    public bool NamesThePartTooLate { get; init; }

    /// <summary>All that was written, stdout and stderr together, in the order it came.</summary>
    public string Screen => _screen.ToString();

    /// <summary>What a script reading stdout gets.</summary>
    public string Output => _output.ToString();

    /// <summary>What went to stderr.</summary>
    public string Errors => _errors.ToString();

    /// <summary>What happened to the host: started, stopped, disposed.</summary>
    public IReadOnlyList<string> Steps => _steps.All;

    /// <summary>Makes the host as a program does and runs it, with the console in the test's hands.</summary>
    public async Task RunAsync(Func<IHost, Task> run)
    {
        var (input, output, errors) = (Console.In, Console.Out, Console.Error);
        string folder = TestPaths.FreshFolder();
        try
        {
            Console.SetIn(new StringReader(string.Concat(typed.Select(line => $"{line}\n"))));
            Console.SetOut(new CopyingWriter(_output, _screen));
            Console.SetError(new CopyingWriter(_errors, _screen));
            if (NamesThePartTooLate) Console.SetIn(OwnReader(Console.In));
            var host = Compose(folder);
            if (!NamesThePartTooLate) Console.SetIn(OwnReader(Console.In));
            await run(host);
        }
        finally
        {
            Console.SetIn(input);
            Console.SetOut(output);
            Console.SetError(errors);
            AgentLogging.ShowOnConsole(ConsoleLogMode.All);
            AgentLogging.Configure(null);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The host, with every test toolset in its catalogue and nothing read from this machine.</summary>
    private IHost Compose(string folder)
    {
        File.WriteAllText(Path.Combine(folder, "appsettings.json"), "{}");
        var bare = new HostApplicationBuilderSettings
        {
            ContentRootPath = folder,
            DisableDefaults = true
        };
        var settings = new Dictionary<string, string?>
        {
            ["Agent:WorkspaceRoot"] = folder,
            // Blank, so no exchange rates are fetched from the network.
            ["Agent:RatesUrl"] = "",
            ["Llm:Profile"] = Scripted,
            [$"Llm:Profiles:{Scripted}:Provider"] = Scripted,
            [$"Llm:Profiles:{Scripted}:Alias"] = Scripted
        };
        if (ConsoleLog is not null) settings["Agent:ConsoleLog"] = ConsoleLog;
        var builder = Host.CreateApplicationBuilder(bare);
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddLouisAgent(agent =>
        {
            agent.Provider(new ScriptedProvider(Model)).Console()
                .Audit(InMemoryAuditSink.Shared).AddCatalog(TestTools.Catalog);
            if (NamesThePartTooLate) agent.ChatLines();
        });
        builder.Services.AddHostedService(_ => _steps);
        if (Keys is not null) PutIn(new KeyboardLines(Console.In, Keys.OpenKeyboard()), builder.Services);
        return builder.Build();
    }

    /// <summary>Does what the part does as a program is composed, with this reader.</summary>
    private static void PutIn(KeyboardLines keyboard, IServiceCollection services)
    {
        Console.SetIn(keyboard);
        services.AddSingleton(keyboard);
        services.AddSingleton(new ChatLines());
    }

    /// <summary>The model's one answer.</summary>
    private static ChatResponse SayAnswer(IList<ChatMessage> messages) =>
        new(new ChatMessage(ChatRole.Assistant, Answer));

    /// <summary>The provider that hands the host the scripted model.</summary>
    private sealed class ScriptedProvider(IChatClient model) : ILlmProvider
    {
        /// <summary>The name a profile picks it by.</summary>
        public string Name => Scripted;

        /// <summary>The scripted model, whatever the settings.</summary>
        public IChatClient Create(LlmOptions options) => model;
    }

    /// <summary>Writes down when the host starts it, stops it and disposes it.</summary>
    private sealed class HostSteps : IHostedService, IDisposable
    {
        /// <summary>Every step so far, in order.</summary>
        public List<string> All { get; } = [];

        /// <summary>Writes down the start.</summary>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            All.Add("start");
            return Task.CompletedTask;
        }

        /// <summary>Writes down the stop.</summary>
        public Task StopAsync(CancellationToken cancellationToken)
        {
            All.Add("stop");
            return Task.CompletedTask;
        }

        /// <summary>Writes down that the host was disposed.</summary>
        public void Dispose() => All.Add("dispose");
    }

    /// <summary>
    /// A stream of the console: what is written is kept as its own, and on the screen both streams share.
    /// </summary>
    private sealed class CopyingWriter(StringWriter own, StringWriter screen) : TextWriter
    {
        /// <summary>The text is only kept, never encoded.</summary>
        public override Encoding Encoding => Encoding.Unicode;

        /// <summary>Keeps one character.</summary>
        public override void Write(char value) => Write(value.ToString());

        /// <summary>Keeps the text.</summary>
        public override void Write(string? value)
        {
            // The log writes from other threads than the chat.
            lock (screen)
            {
                own.Write(value);
                screen.Write(value);
            }
        }
    }
}
