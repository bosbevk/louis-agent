namespace LouisAgent.Abstractions.Guardrails.Workspace.Patches;

/// <summary>
/// What git wrote above one file's changes in a patch, read by the format git documents: every name the file goes by,
/// its old one too, and whether they could be read for certain.
/// </summary>
/// <param name="Names">The file's names, each perhaps still behind the <c>a/</c> or <c>b/</c> git puts there.</param>
/// <param name="IsReadable">There is a name, and the names are all of the file's.</param>
/// <seealso href="https://git-scm.com/docs/diff-format">Git: the diff formats</seealso>
internal sealed record PatchHeader(IReadOnlyList<string> Names, bool IsReadable)
{
    /// <summary>How the first line of every file's part starts, whatever kind of diff it is.</summary>
    private const string Start = "diff --";

    /// <summary>The first line of a file compared with one other: its old name, a space and its new one.</summary>
    private const string TwoNames = "diff --git ";

    /// <summary>The first line of a merge's or a conflict's file, which has one name.</summary>
    private static readonly string[] OneName = ["diff --cc ", "diff --combined "];

    /// <summary>The lines that name the file as it was.</summary>
    private static readonly string[] OldName = ["rename from ", "copy from ", "--- "];

    /// <summary>The lines that name the file as it is.</summary>
    private static readonly string[] NewName = ["rename to ", "copy to ", "+++ "];

    /// <summary>What the changes themselves start with, where the header has ended.</summary>
    private static readonly string[] Changes = ["@@", "Binary files ", "GIT binary patch"];

    /// <summary>What stands for the file that isn't there, when one is new or deleted.</summary>
    private const string NoFile = "/dev/null";

    /// <summary>A file's part of a patch starts at this place, which is the start of a line.</summary>
    public static bool StartsAt(string patch, int at) =>
        (string.CompareOrdinal(patch, at, Start, 0, Start.Length) == 0 || patch[at] == PatchLine.Escape)
        && PatchLine.At(patch, at).StartsWith(Start, StringComparison.Ordinal);

    /// <summary>The header of one file's part of a patch, which starts at its first line.</summary>
    public static PatchHeader Parse(string section)
    {
        var names = new List<string>();
        bool isNamed = TryReadFirst(PatchLine.At(section, 0), names);

        // The lines below it name the file again, and both a rename's or a copy's names, up to the changes.
        bool hasOld = false;
        bool hasNew = false;
        for (int at = PatchLine.EndOf(section, 0); at < section.Length; at = PatchLine.EndOf(section, at))
        {
            string line = PatchLine.At(section, at);
            if (After(line, Changes) is not null) break;

            string? old = After(line, OldName);
            string? @new = After(line, NewName);
            if ((old ?? @new) is not { } written) continue;
            if (!TryReadName(written, names)) return new PatchHeader(names, IsReadable: false);
            hasOld |= old is not null;
            hasNew |= @new is not null;
        }

        return new PatchHeader(names, names.Count > 0 && (isNamed || (hasOld && hasNew)));
    }

    /// <summary>Reads the names in a first line, when it holds them for certain.</summary>
    private static bool TryReadFirst(string line, List<string> names)
    {
        if (After(line, OneName) is { } name) return TryReadName(name, names);
        return After(line, [TwoNames]) is { } two && TryReadTwo(two, names);
    }

    /// <summary>
    /// Reads the two names of a first line, one space between them, though a name may hold spaces too.
    /// </summary>
    private static bool TryReadTwo(string written, List<string> names)
    {
        // A quoted name says itself where it ends, and a name that isn't quoted holds no quote.
        if (QuotedPath.TryRead(written, out string first, out string rest))
        {
            names.Add(first);
            return rest.StartsWith(' ') && TryReadName(rest[1..], names);
        }

        int quoted = written.IndexOf($" {QuotedPath.Quote}", StringComparison.Ordinal);
        if (quoted >= 0) return TryReadName(written[..quoted], names) && TryReadName(written[(quoted + 1)..], names);

        // Neither is quoted: git writes the same name twice here, and says a rename's or a copy's on lines of its own.
        int before = names.Count;
        for (int space = written.IndexOf(' '); space >= 0; space = written.IndexOf(' ', space + 1))
            if (IsSameFile(written[..space], written[(space + 1)..]))
                names.Add(written[..space]);
        return names.Count > before;
    }

    /// <summary>Both are one file's name, once the prefix git puts before each is off.</summary>
    private static bool IsSameFile(string old, string @new) =>
        old.Length > 0 && (old == @new || WithoutPrefix(old) == WithoutPrefix(@new));

    /// <summary>A name without its first folder, where git puts its <c>a/</c>, <c>b/</c> or another letter.</summary>
    private static string WithoutPrefix(string name) => name[(name.IndexOf('/') + 1)..];

    /// <summary>Reads one name that takes the rest of its line, quoted or not.</summary>
    private static bool TryReadName(string written, List<string> names)
    {
        // Git ends a name that holds a space with a tab on the --- and +++ lines.
        string name = written.EndsWith('\t') ? written[..^1] : written;
        if (name == NoFile) return true;
        if (name.StartsWith(QuotedPath.Quote))
        {
            if (!QuotedPath.TryRead(name, out name, out string rest) || rest.Length > 0) return false;
        }

        names.Add(name);
        return name.Length > 0;
    }

    /// <summary>What follows the first of these starts the line has, or none.</summary>
    private static string? After(string line, string[] starts) =>
        starts.FirstOrDefault(start => line.StartsWith(start, StringComparison.Ordinal)) is { } found
            ? line[found.Length..]
            : null;
}
