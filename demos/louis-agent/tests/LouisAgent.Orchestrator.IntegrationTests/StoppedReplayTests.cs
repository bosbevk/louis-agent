using LouisAgent.Abstractions.Tools;
using LouisAgent.Orchestrator.Comms;
using LouisAgent.Orchestrator.Tools.Checks;
using LouisAgent.Testing;
using LouisAgent.Testing.Stopping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Orchestrator.IntegrationTests;

/// <summary>
/// A replayed request stops with the run that asked for it, the service it started too. The service is a small console
/// project made for the test, which ticks instead of answering.
/// </summary>
[Category("Integration")]
public class StoppedReplayTests
{
    /// <summary>How long .NET may take to build the service and start it.</summary>
    private static readonly TimeSpan BuildLimit = TimeSpan.FromMinutes(3);

    /// <summary>The service: it ticks for a minute, far longer than the test watches it.</summary>
    private const string Service =
        $$"""
          for (int i = 0; i < 60; i++)
          {
              File.AppendAllText("{{TickFile.Name}}", "tick\n");
              Thread.Sleep(1000);
          }
          """;

    private const string ServiceProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net11.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>
        </Project>
        """;

    private string _dir = null!;

    /// <summary>The service's repository, with its one project.</summary>
    [SetUp]
    public void SetUp()
    {
        _dir = Directory.CreateTempSubdirectory("stopped-replay-").FullName;
        Directory.CreateDirectory(Path.Combine(_dir, "src"));
        File.WriteAllText(Path.Combine(_dir, "src", "Ticking.csproj"), ServiceProject);
        File.WriteAllText(Path.Combine(_dir, "src", "Program.cs"), Service);
    }

    /// <summary>The repository goes with the test, unless something that wasn't stopped still holds it.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>The service is stopped with the replay's call.</summary>
    [Test]
    public async Task AReplay_StopsWithItsCall()
    {
        var found = ProcessRunner.Run("dotnet", ["--version"], _dir, TimeSpan.FromMinutes(1), ChildAccount.Host);
        Outside.Tool(found.ExitCode == 0, $"dotnet is not installed: {found.Output}");
        var ticks = new TickFile(_dir);
        var request = new AIFunctionArguments
        {
            ["method"] = "order-total",
            ["orderId"] = 1003
        };

        using var call = new StartedCall(StartedCall.FunctionOf(Checks(), nameof(FixChecks.ReplayRequest)), request);
        await ticks.WaitForFirstTickAsync(BuildLimit);

        await call.AssertStopsAsync();
        Assert.That(await ticks.IsGrowingAsync(), Is.False, "the service still runs");
    }

    /// <summary>The checks of a fix in this repository.</summary>
    private FixChecks Checks()
    {
        var options = new OrchestratorOptions
        {
            ServiceRoot = _dir,
            ServiceProject = "src",
            StateDirectory = Path.Combine(_dir, "state"),
            ReplayErrorsDirectory = Path.Combine(_dir, "replay"),
            SkillsDirectory = _dir
        };
        var comms = new CommsLog(Path.Combine(_dir, "state", "agent-comms.md"));
        return new FixChecks(options, ChildAccount.Host, new HashSet<string> { "order-total" }, comms);
    }
}
