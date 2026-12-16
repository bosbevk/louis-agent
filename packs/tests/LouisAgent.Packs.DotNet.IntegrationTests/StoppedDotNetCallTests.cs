using System.Diagnostics;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Catalog;
using Microsoft.Extensions.AI;

namespace LouisAgent.Packs.DotNet.IntegrationTests;

/// <summary>
/// Stopping a .NET tool's call stops the build, the tests or the program it started, while a package edit finishes.
/// </summary>
[Category("Integration")]
public class StoppedDotNetCallTests
{
    /// <summary>How long a call may still take once its token is cancelled.</summary>
    private static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(10);

    /// <summary>How long the program's build and start may take.</summary>
    private static readonly TimeSpan StartLimit = TimeSpan.FromMinutes(2);

    private string _root = null!;
    private string _ticks = null!;

    /// <summary>A workspace holding a program that writes a tick every second for half a minute.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("stopped-dotnet-").FullName;
        _ticks = Path.Combine(_root, "ticks.txt");
        File.WriteAllText(Path.Combine(_root, "App.csproj"),
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net11.0</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(_root, "Program.cs"),
            """
            for (int tick = 0; tick < 30; tick++)
            {
                File.AppendAllText(args[0], "tick\n");
                Thread.Sleep(1000);
            }
            """);
    }

    /// <summary>Clears the workspace, unless a program that wasn't stopped still holds it.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>The program a run started stops with its call, and so does the dotnet that runs it.</summary>
    [Test]
    public async Task ARunningProgram_StopsWithItsCall()
    {
        var arguments = new AIFunctionArguments { ["project"] = "App.csproj", ["arguments"] = $"\"{_ticks}\"" };
        using var stop = new CancellationTokenSource();
        Task<object?> call = Task.Run(async () =>
            await Function(nameof(DotNetTools.DotNetRun)).InvokeAsync(arguments, stop.Token));
        using var late = new CancellationTokenSource(StartLimit);
        while (!File.Exists(_ticks)) await Task.Delay(TimeSpan.FromMilliseconds(50), late.Token);

        var watch = Stopwatch.StartNew();
        await stop.CancelAsync();
        await Task.WhenAny(call, Task.Delay(StopLimit));

        Assert.That(call.IsCompleted, Is.True, $"still running after {StopLimit.TotalSeconds:0} s");
        await TestContext.Out.WriteLineAsync($"ended after {watch.Elapsed.TotalSeconds:0.0} s");
        Assert.That(async () => await call, Throws.InstanceOf<OperationCanceledException>());
        long written = new FileInfo(_ticks).Length;
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.That(new FileInfo(_ticks).Length, Is.EqualTo(written), "the program still runs");
    }

    /// <summary>Each tool that builds, tests, runs or lists is handed its call's token.</summary>
    [TestCase(nameof(DotNetTools.DotNetBuild))]
    [TestCase(nameof(DotNetTools.DotNetRestore))]
    [TestCase(nameof(DotNetTools.DotNetClean))]
    [TestCase(nameof(DotNetTools.DotNetTest))]
    [TestCase(nameof(DotNetTools.DotNetRun))]
    [TestCase(nameof(DotNetTools.DotNetListPackages))]
    public void ACallAlreadyStopped_RunsNothing(string tool)
    {
        var arguments = new AIFunctionArguments { ["project"] = "App.csproj" };

        Assert.That(async () => await Function(tool).InvokeAsync(arguments, new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
    }

    /// <summary>A package edit finishes though its call was stopped, so no project file is left half changed.</summary>
    [Test]
    public async Task APackageEdit_FinishesThoughItsCallWasStopped()
    {
        string project = Path.Combine(_root, "Library.csproj");
        await File.WriteAllTextAsync(project,
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Some.Package" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);
        var arguments = new AIFunctionArguments { ["project"] = "Library.csproj", ["packageId"] = "Some.Package" };

        Assert.That(async () => await Function(nameof(DotNetTools.DotNetRemovePackage))
            .InvokeAsync(arguments, new CancellationToken(canceled: true)), Throws.Nothing);
        Assert.That(await File.ReadAllTextAsync(project), Does.Not.Contain("Some.Package"));
    }

    /// <summary>The .NET tools over the workspace.</summary>
    private DotNetTools Tools => new(_root, ChildAccount.Host);

    /// <summary>The function the engine makes of this tool.</summary>
    private AIFunction Function(string tool) =>
        AgentCatalog.FunctionOf(typeof(DotNetTools).GetMethod(tool)!, _ => Tools);
}
