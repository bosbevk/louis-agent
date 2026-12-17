namespace LouisAgent.Testing.Stopping;

/// <summary>A small program a test writes to stand for a real one, such as an interpreter that never answers.</summary>
public static class ProgramFile
{
    /// <summary>Writes the program, ready to run, and hands back where it is.</summary>
    /// <param name="folder">The folder it is written in.</param>
    /// <param name="batch">What it does on Windows, as a batch file's lines.</param>
    /// <param name="shell">What it does elsewhere, as a shell script's lines.</param>
    public static string Write(string folder, string[] batch, string[] shell)
    {
        // A batch file jumps to its labels reliably only when its lines end as Windows ends them.
        if (OperatingSystem.IsWindows())
        {
            string batchFile = Path.Combine(folder, "program.cmd");
            File.WriteAllText(batchFile, string.Join("\r\n", ["@echo off", .. batch, ""]));
            return batchFile;
        }

        string shellFile = Path.Combine(folder, "program.sh");
        File.WriteAllText(shellFile, string.Join('\n', ["#!/bin/sh", .. shell, ""]));
        File.SetUnixFileMode(shellFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return shellFile;
    }
}
