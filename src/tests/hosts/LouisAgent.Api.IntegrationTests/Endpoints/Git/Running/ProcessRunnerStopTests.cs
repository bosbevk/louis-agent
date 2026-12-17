using LouisAgent.Abstractions.Tools;
using LouisAgent.Testing.Stopping;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git.Running;

/// <summary>What stops a program the API runs apart: its caller leaving ends it, and it ticks no more.</summary>
[Category("Integration")]
public class ProcessRunnerStopTests
{
    /// <summary>How long the script ticks, in seconds, when nothing stops it.</summary>
    private const int Outlives = 25;

    private string _folder = null!;
    private TickFile _ticks = null!;

    /// <summary>A folder for the script to tick in.</summary>
    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("run-apart-").FullName;
        _ticks = new TickFile(_folder);
    }

    /// <summary>The folder goes with the test, unless something that wasn't stopped still holds it.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>A program run apart is stopped when its caller leaves, and ticks no more.</summary>
    [Test]
    public async Task AProgramRunApart_IsStoppedWithItsCaller()
    {
        var found = ProcessRunner.Run("bash", ["-c", "true"], _folder, TimeSpan.FromSeconds(10), ChildAccount.Host);
        Outside.Tool(found.ExitCode == 0, $"bash is not installed: {found.Output}");
        var start = ProcessRunner.CreateStartInfo("bash", ["-c", TickFile.BashLoop(Outlives)], _folder,
            ChildAccount.Host);
        using var leaves = new CancellationTokenSource();

        var running = ProcessRunner.RunApartAsync(start, TimeSpan.FromSeconds(Outlives * 2), leaves.Token);
        await _ticks.WaitForFirstTickAsync();
        await leaves.CancelAsync();

        await Task.WhenAny(running, Task.Delay(StartedCall.StopLimit));
        Assert.That(running.IsCompleted, Is.True, $"still running after {StartedCall.StopLimit.TotalSeconds:0} s");
        Assert.That(async () => await running, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(await _ticks.StopsGrowingAsync(StartedCall.StopLimit), Is.True, "the script still ticks");
    }
}
