using System.Text;
using System.Text.RegularExpressions;

namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>
/// A patch of several files with the content of its secret files taken out, for a tool and for the web app alike;
/// which file is a secret is <see cref="SensitiveFiles"/>' to say.
/// </summary>
public static partial class SecretDiffs
{
    /// <summary>
    /// The patch with each secret file's part cut down to its "diff --git" line, so the file is still listed, and
    /// the caller's own words where its content was.
    /// </summary>
    /// <param name="patch">What <c>git diff</c> or <c>git show</c> printed.</param>
    /// <param name="instead">What stands where a secret file's content was, ending in a line break.</param>
    public static string Hide(string patch, string instead)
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
            result.Append(end < 0 ? $"{section}\n" : section[..(end + 1)]).Append(instead);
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
}
