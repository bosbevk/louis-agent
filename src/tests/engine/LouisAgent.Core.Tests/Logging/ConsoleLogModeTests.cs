using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Tests.Logging;

/// <summary>
/// <c>Agent:ConsoleLog</c> keeps the ordinary lines off the console, from the host's first line on, and never a warning
/// or an error. The run's log file has every line whatever is chosen.
/// </summary>
[NonParallelizable]
public class ConsoleLogModeTests
{
    /// <summary>The setting's key.</summary>
    private const string Key = "Agent:ConsoleLog";

    private TextWriter _error = null!;
    private StringWriter _console = null!;
    private string _directory = null!;

    /// <summary>Takes the console over, and makes a log folder.</summary>
    [SetUp]
    public void TakeTheConsole()
    {
        _error = Console.Error;
        Console.SetError(_console = new StringWriter());
        _directory = Directory.CreateTempSubdirectory("console-log-").FullName;
        AgentLogging.Configure(null);
    }

    /// <summary>Puts the process's one logger back as every other test expects it.</summary>
    [TearDown]
    public void PutTheLoggingBack()
    {
        AgentLogging.ShowOnConsole(ConsoleLogMode.All);
        AgentLogging.Configure(null);
        Console.SetError(_error);
        Directory.Delete(_directory, recursive: true);
    }

    /// <summary>The console has the warning and the error alone, and the run file has every line.</summary>
    [Test]
    public void Warnings_KeepsTheRestOffTheConsole_AndTheRunFileHasAll()
    {
        AgentLogging.ShowOnConsole(ConsoleLogMode.Warnings);
        AgentLogging.Configure(_directory);
        string runFile = AgentLogging.RunFile!;

        LogOneOfEach("here");
        AgentLogging.Configure(null);

        string[] kept = File.ReadAllLines(runFile);
        Assert.Multiple(() =>
        {
            Assert.That(LinesOnTheConsole(), Is.EqualTo(new[] { "[WARN] warned here", "[ERROR] failed here" }));
            Assert.That(kept.Select(line => line[(line.IndexOf('[')..)]), Is.EqualTo(new[]
            {
                $"[INFO] Logging to {runFile}", "[DEBUG] looked here", "[INFO] told here", "[TOOL] ran here",
                "[WARN] warned here", "[ERROR] failed here"
            }));
        });
    }

    /// <summary>A flush makes the logger again, and the console shows no more after it than before.</summary>
    [Test]
    public void Warnings_StillHolds_AfterAFlush()
    {
        AgentLogging.ShowOnConsole(ConsoleLogMode.Warnings);
        AgentLogging.Configure(_directory);

        AgentLogging.Flush();
        LogOneOfEach("after");

        Assert.That(LinesOnTheConsole(), Is.EqualTo(new[] { "[WARN] warned after", "[ERROR] failed after" }));
    }

    /// <summary>A program that sets nothing sees every line, a developer's among them.</summary>
    [Test]
    public void ByDefault_TheConsoleShowsEveryLine()
    {
        AgentLogging.ShowOnConsole(new AgentOptions().ConsoleLog);

        LogOneOfEach("here");

        Assert.That(LinesOnTheConsole(), Is.EqualTo(new[]
        {
            "[DEBUG] looked here", "[INFO] told here", "[TOOL] ran here", "[WARN] warned here", "[ERROR] failed here"
        }));
    }

    /// <summary>No choice there is, now or later, hides a warning or anything worse.</summary>
    [Test]
    public void NoChoice_HidesAWarningOrWorse([Values] ConsoleLogMode mode)
    {
        AgentLogging.ShowOnConsole(mode);

        ILogger log = AgentLogging.For<ConsoleLogModeTests>();
        log.LogWarning("warned");
        log.LogError("failed");
        log.LogCritical("fell over");

        Assert.That(LinesOnTheConsole(),
            Is.SupersetOf(new[] { "[WARN] warned", "[ERROR] failed", "[FATAL] fell over" }));
    }

    /// <summary>
    /// It holds before the host is built: neither a line of the program's composing nor one of a service as it starts
    /// is on the console, and their warnings are.
    /// </summary>
    [Test]
    public async Task Warnings_HoldsFromTheHostsFirstLine()
    {
        HostApplicationBuilder builder = BuilderWith("warnings");
        builder.AddLouisAgent(_ => LogOneOfEach("composing"));
        builder.Services.AddHostedService(_ => new StartsWith(() => LogOneOfEach("starting")));
        using IHost host = builder.Build();

        await host.StartAsync();
        await host.StopAsync();

        Assert.That(LinesOnTheConsole(), Is.EqualTo(new[]
        {
            "[WARN] warned composing", "[ERROR] failed composing", "[WARN] warned starting", "[ERROR] failed starting"
        }));
    }

    /// <summary>
    /// A word it doesn't know stops the start and names the key, and until then every line is shown.
    /// </summary>
    [Test]
    public void AnUnknownWord_ShowsEveryLine_AndStopsTheStart_NamingTheKey()
    {
        AgentLogging.ShowOnConsole(ConsoleLogMode.Warnings);
        HostApplicationBuilder builder = BuilderWith("errors");
        builder.AddLouisAgent(_ => LogOneOfEach("composing"));
        using IHost host = builder.Build();

        Assert.Multiple(() =>
        {
            Assert.That(LinesOnTheConsole(), Does.Contain("[INFO] told composing"));
            Assert.That(async () => await host.StartAsync(), Throws.Exception.With.Message.Contains(Key));
        });
    }

    /// <summary>A host made from finished settings, a tools-only one too, follows them.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void AHostMadeFromItsSettings_FollowsThem(bool hasToolsOnly)
    {
        AgentOptions agent = TestPaths.Agent();
        agent.ConsoleLog = ConsoleLogMode.Warnings;
        var settings = new CoreSettings(agent, new LlmSettings(), new EngineLimits());

        if (hasToolsOnly) AgentHost.BuildToolHost(AgentCatalog.CoreOnly, settings, InMemoryAuditSink.Services);
        else AgentHost.Build(AgentCatalog.CoreOnly, InMemoryAuditSink.Services, settings, new NoModelFactory());
        LogOneOfEach("after");

        Assert.Multiple(() =>
        {
            Assert.That(LinesOnTheConsole(), Has.None.StartsWith("[INFO]").And.None.StartsWith("[TOOL]"));
            Assert.That(LinesOnTheConsole(), Does.Contain("[WARN] warned after"));
        });
    }

    /// <summary>A host's builder that reads nothing but this one setting.</summary>
    private static HostApplicationBuilder BuilderWith(string consoleLog)
    {
        var bare = new HostApplicationBuilderSettings { DisableDefaults = true };
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(bare);
        var settings = new Dictionary<string, string?> { [Key] = consoleLog };
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }

    /// <summary>One line of each kind a host writes, a tool's tag among them, each saying where it is from.</summary>
    private static void LogOneOfEach(string where)
    {
        ILogger log = AgentLogging.For<ConsoleLogModeTests>();
        log.LogDebug("looked {Where:l}", where);
        log.LogInformation("told {Where:l}", where);
        var tool = new Dictionary<string, object> { [AgentLogging.TagProperty] = "TOOL" };
        using (log.BeginScope(tool)) log.LogInformation("ran {Where:l}", where);
        log.LogWarning("warned {Where:l}", where);
        log.LogError("failed {Where:l}", where);
    }

    /// <summary>What a person reads on the console, line by line.</summary>
    private string[] LinesOnTheConsole() =>
        _console.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>A service that does this as the host starts.</summary>
    private sealed class StartsWith(Action onStart) : IHostedService
    {
        /// <summary>Does it.</summary>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            onStart();
            return Task.CompletedTask;
        }

        /// <summary>Has nothing to stop.</summary>
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
