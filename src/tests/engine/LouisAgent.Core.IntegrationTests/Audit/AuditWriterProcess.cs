using System.Diagnostics;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.Core.IntegrationTests.Audit;

/// <summary>
/// A writer of the audit record in a process of its own, the test host: started on a folder's file store, and then
/// waited for, read from or killed, its errors kept for a failure.
/// </summary>
internal static class AuditWriterProcess
{
    /// <summary>How long a writer is given to say or do what the test waits for.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    /// <summary>Starts a writer of that many records, named for the writer, once the go file is there.</summary>
    public static Process Start(string folder, int records, string writer, string go, bool holds = false)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = holds,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "LouisAgent.Audit.TestHost.dll"));
        start.ArgumentList.Add(AuditStoreKind.File.Wire());
        start.ArgumentList.Add(folder);
        start.ArgumentList.Add($"{records}");
        start.ArgumentList.Add(writer);
        start.ArgumentList.Add(go);
        if (holds) start.ArgumentList.Add("hold");

        return Process.Start(start)!;
    }

    /// <summary>Waits until a holding writer says its records are on the disk.</summary>
    public static async Task WrittenAsync(Process writer)
    {
        string? said = await writer.StandardOutput.ReadLineAsync().WaitAsync(Patience);
        if (said == "written") return;

        // Its errors are read only once it said something else, since a writer that holds never ends its stream.
        Assert.Fail($"the writer said {said}: {await writer.StandardError.ReadToEndAsync().WaitAsync(Patience)}");
    }

    /// <summary>Waits for the writer to end, and fails the test with its errors if it didn't end well.</summary>
    public static async Task FinishedAsync(Process writer)
    {
        using (writer)
        {
            Task<string> errors = writer.StandardError.ReadToEndAsync();
            await writer.WaitForExitAsync().WaitAsync(Patience);
            Assert.That(writer.ExitCode, Is.Zero, await errors);
        }
    }

    /// <summary>Kills the writer, and waits until its process is gone; one already gone is left as it is.</summary>
    public static async Task KilledAsync(Process writer)
    {
        writer.Kill(entireProcessTree: true);
        await writer.WaitForExitAsync().WaitAsync(Patience);
    }
}
