using System.Diagnostics;
using NUnit.Framework;

namespace LouisAgent.Testing.Secrets;

/// <summary>
/// Makes a folder that leads to another: on Windows a junction, which needs no rights, else a symbolic link, so a
/// test of what a link does runs on every machine.
/// </summary>
public static class FolderLink
{
    /// <summary>Makes the link, failing the test when the machine refuses.</summary>
    public static void Make(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        var start = new ProcessStartInfo("cmd")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string arg in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        // Read both before waiting, so a full pipe can't hold the process.
        string said = $"{process.StandardOutput.ReadToEnd()}{process.StandardError.ReadToEnd()}";
        process.WaitForExit();
        Assert.That(process.ExitCode, Is.Zero, said);
    }

    /// <summary>Takes the link away, never what it leads to, whether its target is there or not.</summary>
    public static void Remove(string link)
    {
        // A junction goes as a folder does; a symbolic link is unlinked as a file, which a folder delete can't do once
        // its target is gone.
        if (OperatingSystem.IsWindows()) Directory.Delete(link);
        else File.Delete(link);
    }
}
