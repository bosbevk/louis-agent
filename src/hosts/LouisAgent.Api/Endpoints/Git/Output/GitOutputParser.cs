using System.Text;
using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts.Git.Output;
using LouisAgent.Api.Messages;

namespace LouisAgent.Api.Endpoints.Git.Output;

/// <summary>Git's formats, parsed: status, commits, and a diff with the content of secret files dropped.</summary>
internal static partial class GitOutputParser
{
    internal const char Field = '\x1f', Record = '\x1e';

    // hash, short hash, author, author date, subject, refs, parents
    internal const string CommitFormat = "%H%x1f%h%x1f%an%x1f%aI%x1f%s%x1f%D%x1f%P";

    /// <summary>
    /// Parses `git status --porcelain=v1 -z`: "XY path", with renames followed by their original path.
    /// </summary>
    internal static List<GitFileStatus> ParseStatus(string output)
    {
        var files = new List<GitFileStatus>();
        var entries = output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < entries.Length; i++)
        {
            string entry = entries[i];
            if (entry.Length < 4) continue;
            char index = entry[0], workTree = entry[1];
            string path = entry[3..];
            // A rename or a copy is followed by the path it came from, which is its own entry.
            string? oldPath = index is 'R' or 'C' && i + 1 < entries.Length ? entries[++i] : null;
            files.Add(new GitFileStatus(path, oldPath, index.ToString(), workTree.ToString()));
        }

        return files;
    }

    /// <summary>Reads the log written with <see cref="CommitFormat"/>, one commit per record.</summary>
    internal static List<GitCommitInfo> ParseCommits(string output) =>
        output.Split(Record).Select(r => r.Trim('\n', '\r')).Where(r => r.Length > 0).Select(ParseCommit).ToList();

    /// <summary>Reads one commit's fields: its refs without a bare HEAD, and its parents.</summary>
    internal static GitCommitInfo ParseCommit(string record)
    {
        string[] f = record.Split(Field);
        string Get(int i) => i < f.Length ? f[i].Trim() : "";
        var refs = Get(5)
            .Split(", ", StringSplitOptions.RemoveEmptyEntries)
            .Select(r => r.Replace("HEAD -> ", ""))
            .Where(r => r != "HEAD")
            .ToList();
        var parents = Get(6).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        return new GitCommitInfo(Get(0), Get(1), Get(2), Get(3), Get(4), refs, parents);
    }

    /// <summary>
    /// Drops the content of secret files from a multi-file patch, keeping each one's "diff --git" line so the file is
    /// still listed.
    /// </summary>
    internal static string Scrub(string patch)
    {
        var result = new StringBuilder();
        foreach (string section in Sections(patch))
        {
            var header = DiffHeader().Match(section);
            if (!header.Success || !SensitiveFiles.IsSensitive(header.Groups[1].Value))
            {
                result.Append(section);
                continue;
            }

            // Keep the "diff --git" line so the file is still listed, but none of its content.
            int end = section.IndexOf('\n');
            result.Append(end < 0 ? $"{section}\n" : section[..(end + 1)])
                .Append(MessageText.Format(ApiGitText.SecretDiffBinary));
        }

        return result.ToString();
    }

    /// <summary>
    /// A patch cut into one section per file, each starting at its "diff --git" line; put back together, the
    /// sections are the patch again.
    /// </summary>
    private static IEnumerable<string> Sections(string patch)
    {
        const string nextFile = "\ndiff --git ";
        int start = 0;
        int at = patch.IndexOf(nextFile, StringComparison.Ordinal);
        while (at >= 0)
        {
            // The section ends with the line break; the next starts on the "diff --git" line.
            yield return patch[start..(at + 1)];
            start = at + 1;
            at = patch.IndexOf(nextFile, start, StringComparison.Ordinal);
        }

        yield return patch[start..];
    }

    /// <summary>
    /// A patch's "diff --git" line, with the file's new path: <c>diff --git a/src/a.cs b/src/a.cs</c> matches, with
    /// <c>src/a.cs</c>; <c>+diff --git a/x b/x</c>, a line of content, does not.
    /// </summary>
    [GeneratedRegex("^diff --git a/.+? b/(.+)$", RegexOptions.Multiline)]
    private static partial Regex DiffHeader();

    /// <summary>A commit's sha, short or whole: <c>abc1234</c> matches, <c>abc123</c> and <c>xyz1234</c> don't.</summary>
    [GeneratedRegex("^[0-9a-fA-F]{7,40}$")]
    internal static partial Regex CommitHash();
}
