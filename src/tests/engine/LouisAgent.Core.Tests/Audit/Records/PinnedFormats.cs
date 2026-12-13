using System.Globalization;
using System.Runtime.CompilerServices;

namespace LouisAgent.Core.Tests.Audit.Records;

/// <summary>
/// The formats pinned beside these tests, each a contract file and a fixture folder named for it. The newest is the one
/// this build writes and reads; every earlier one stays frozen as it was, and is never read again.
/// </summary>
internal static class PinnedFormats
{
    /// <summary>What every pinned format's name starts with, before its number.</summary>
    private const string Prefix = "format-";

    /// <summary>The newest format's file or folder with this ending, such as ".contract.json" or ".fixture".</summary>
    public static string Newest(string ending, [CallerFilePath] string caller = "")
    {
        string beside = Path.GetDirectoryName(caller)!;
        return Directory.EnumerateFileSystemEntries(beside, $"{Prefix}*{ending}")
            .MaxBy(path => NumberOf(Path.GetFileName(path), ending))!;
    }

    /// <summary>The format's number in a pinned name, so format-10 comes after format-9.</summary>
    private static int NumberOf(string name, string ending) =>
        int.Parse(name[Prefix.Length..^ending.Length], CultureInfo.InvariantCulture);
}
