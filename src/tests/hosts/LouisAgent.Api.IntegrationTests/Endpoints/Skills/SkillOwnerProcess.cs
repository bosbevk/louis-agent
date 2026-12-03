using System.Diagnostics;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Skills;

/// <summary>
/// The skills' owner as a process of its own: the API on a skills folder, listening on a free port, stopped with the
/// test. Every other host in a test reaches it only over HTTP, as one container reaches another.
/// </summary>
internal sealed class SkillOwnerProcess : IDisposable
{
    /// <summary>How long the owner may take to start and say where it listens.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly Process _process;

    /// <summary>Set once it was stopped, so a test that stops it early and the tear-down stop it once.</summary>
    private bool _stopped;

    /// <summary>Holds the started process and the address it said.</summary>
    private SkillOwnerProcess(Process process, Uri address)
    {
        _process = process;
        Address = address;
    }

    /// <summary>Where the owner listens, with a closing slash, as a host names its owner.</summary>
    public Uri Address { get; }

    /// <summary>Starts the owner on this skills folder and key, and waits for the address it listens on.</summary>
    public static async Task<SkillOwnerProcess> StartAsync(string skillsFolder, string key)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "LouisAgent.Skills.TestHost.dll"));
        start.ArgumentList.Add(skillsFolder);
        start.ArgumentList.Add(key);
        var process = Process.Start(start)!;
        // Both pipes are read to their end, so neither fills and stalls it; ASP.NET's own console logs share stdout,
        // so the address is the first line there that is one.
        _ = process.StandardError.ReadToEndAsync();
        using var waiting = new CancellationTokenSource(Patience);
        string? line;
        do line = await process.StandardOutput.ReadLineAsync(waiting.Token);
        while (line is not null && !line.StartsWith("http://", StringComparison.Ordinal));
        Assert.That(line, Is.Not.Null, "the skills' owner ended before it said its address");
        _ = process.StandardOutput.ReadToEndAsync();

        return new SkillOwnerProcess(process, new Uri($"{line!.TrimEnd('/')}/"));
    }

    /// <summary>Stops the owner, whatever it was doing, and everything it started.</summary>
    public void Dispose()
    {
        if (_stopped) return;

        _stopped = true;
        if (!_process.HasExited) _process.Kill(entireProcessTree: true);
        _process.WaitForExit();
        _process.Dispose();
    }
}
