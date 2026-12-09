using System.Diagnostics;
using LouisAgent.Testing;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// No file this repository tracks is one the stacks' doors name as a secret, so a name that only looks like one fails
/// here, in CI, and never first at a stack's start.
/// </summary>
[Category("Integration")]
public class TrackedFilesTests
{
    /// <summary>How long the module and git get to list them.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    // The scan's own name check, from its own file, over git's own list, each path a line of output; the paths come
    // in through the environment, never inside the command.
    private const string Command =
        """
        Import-Module (Join-Path $env:REPO_ROOT 'src/tools/StackSecrets/StrayScan.psm1') -Force
        git -C $env:REPO_ROOT ls-files | Where-Object { Test-SecretName (Split-Path $_ -Leaf) }
        """;

    [Test]
    public void NoTrackedFile_IsOneTheDoorsName()
    {
        Outside.Tool(IsOnPath("pwsh") && IsOnPath("git"), "pwsh or git isn't installed");
        var start = new ProcessStartInfo("pwsh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-Command", Command })
            start.ArgumentList.Add(arg);
        start.Environment["REPO_ROOT"] = TestPaths.RepoRoot;

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        bool ended = process.WaitForExit(Patience);
        if (!ended) process.Kill(entireProcessTree: true);
        var named = output.Result.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        Assert.That((ended, process.ExitCode, error.Result.Trim()), Is.EqualTo((true, 0, "")));
        Assert.That(named, Is.Empty, "a tracked file the doors would refuse a start beside");
    }

    /// <summary>Whether a program by that name is on the PATH.</summary>
    private static bool IsOnPath(string program) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
        .Any(folder => File.Exists(Path.Combine(folder, program))
            || File.Exists(Path.Combine(folder, $"{program}.exe")));
}
