using System.Diagnostics;

namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>How a script of the publish workflow ended: its exit code, and what it wrote on each stream.</summary>
internal sealed record ScriptRun(int ExitCode, string Output, string Error)
{
    /// <summary>Longer than a script or git ever take, so a run still going has hung.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Runs a program to its end and hands back what it wrote; one that hangs is stopped, and fails the test.
    /// </summary>
    public static ScriptRun Of(ProcessStartInfo start)
    {
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(Patience))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{start.FileName} did not end within {Patience}");
        }

        return new ScriptRun(process.ExitCode, output.Result, error.Result);
    }
}
