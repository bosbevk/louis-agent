using System.Text;
using LouisAgent.Abstractions.Guardrails.Workspace.Patches;

namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>
/// A patch of several files with the content of its secret files taken out, for a tool and for the web app alike;
/// which file is a secret is <see cref="SensitiveFiles"/>' to say. It takes the patch whole and as git wrote it.
/// </summary>
public static class SecretDiffs
{
    /// <summary>
    /// The patch with a file's part cut down to its first line, so the file is still listed, and the caller's own words
    /// where its content was, when any of the file's names is a secret's or its header can't be read.
    /// </summary>
    /// <param name="patch">What <c>git diff</c> or <c>git show</c> printed.</param>
    /// <param name="instead">What stands where a secret file's content was, ending in a line break.</param>
    public static string Hide(string patch, string instead)
    {
        var result = new StringBuilder();
        foreach (string section in Sections(patch))
        {
            if (IsShown(section))
            {
                result.Append(section);
                continue;
            }

            // Keep the first line so the file is still listed, but none of its content.
            string first = section[..PatchLine.EndOf(section, 0)];
            result.Append(first.EndsWith('\n') ? first : $"{first}\n").Append(instead);
        }

        return result.ToString();
    }

    /// <summary>The section is no file's part, or its header says for certain that the file is no secret.</summary>
    private static bool IsShown(string section)
    {
        if (section.Length == 0 || !PatchHeader.StartsAt(section, 0)) return true;

        var header = PatchHeader.Parse(section);
        return header.IsReadable && !header.Names.Any(SensitiveFiles.IsSensitive);
    }

    /// <summary>
    /// A patch cut into one section per file, each starting at its header, with whatever comes before the first; put
    /// back together, the sections are the patch again.
    /// </summary>
    private static IEnumerable<string> Sections(string patch)
    {
        int start = 0;
        for (int at = 0; at < patch.Length; at = PatchLine.EndOf(patch, at))
        {
            if (at == start || !PatchHeader.StartsAt(patch, at)) continue;
            yield return patch[start..at];
            start = at;
        }

        yield return patch[start..];
    }
}
