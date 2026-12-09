using System.Text;
using System.Text.RegularExpressions;

namespace LouisAgent.Coding.Tests.Host;

/// <summary>
/// The rules of a <c>.dockerignore</c>, read as Docker reads them, so a test can ask whether a path reaches the build.
/// A path is left out when the last rule that matches it, or one of its folders, leaves it out.
/// </summary>
/// <remarks>
/// Docker's rules: <c>**</c> stands for any number of folders, <c>*</c> and <c>?</c> stay inside one name, a leading
/// <c>/</c> is dropped, and a rule that starts with <c>!</c> lets back in what an earlier one left out. Bracketed
/// character ranges match one character, with <c>^</c> excluding the range.
/// </remarks>
/// <seealso href="https://docs.docker.com/build/concepts/context/#dockerignore-files">Docker: .dockerignore files</seealso>
internal sealed record DockerIgnore(IReadOnlyList<DockerIgnore.Rule> Rules)
{
    /// <summary>One line of the file: its pattern as a regular expression, and whether it lets a path in.</summary>
    internal sealed record Rule(Regex Pattern, bool LetsBackIn);

    /// <summary>The rules of a <c>.dockerignore</c>'s text, comments and blank lines skipped.</summary>
    public static DockerIgnore Parse(string text) =>
        new([
            .. text.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .Select(RuleOf)
        ]);

    /// <summary>Whether the build leaves the path out, the path relative to the context with forward slashes.</summary>
    public bool LeavesOut(string path)
    {
        // A path is left out when it or any of its folders is: each one asked of every rule, the last match deciding.
        string[] names = path.Split('/');
        var paths = Enumerable.Range(1, names.Length).Select(count => string.Join('/', names.Take(count)));
        return paths.Any(candidate =>
            Rules.LastOrDefault(rule => rule.Pattern.IsMatch(candidate)) is { LetsBackIn: false });
    }

    /// <summary>One line as a rule, its glob turned into an anchored regular expression.</summary>
    private static Rule RuleOf(string line)
    {
        bool letsBackIn = line.StartsWith('!');
        // Docker cleans each pattern first, which drops a leading and a trailing slash.
        string glob = (letsBackIn ? line[1..] : line).Trim('/');
        var pattern = new StringBuilder("^");
        for (int index = 0; index < glob.Length; index++)
        {
            pattern.Append(glob[index] switch
            {
                '*' when glob[index..].StartsWith("**/", StringComparison.Ordinal) => Skip(ref index, 2, "(.*/)?"),
                '*' when glob[index..].StartsWith("**", StringComparison.Ordinal) => Skip(ref index, 1, ".*"),
                '*' => "[^/]*",
                '?' => "[^/]",
                '[' => CharacterRange(glob, ref index),
                var letter => Regex.Escape(letter.ToString())
            });
        }

        return new Rule(new Regex($"{pattern}$", RegexOptions.NonBacktracking), letsBackIn);
    }

    /// <summary>Copies a bracketed range, keeping a negated range inside a single path segment.</summary>
    private static string CharacterRange(string glob, ref int index)
    {
        int end = glob.IndexOf(']', index + 1);
        string range = glob[index..(end + 1)];
        index = end;
        return range.StartsWith("[^", StringComparison.Ordinal) ? range.Insert(2, "/") : range;
    }

    /// <summary>Moves past the characters a <c>**</c> took, and gives what it stands for.</summary>
    private static string Skip(ref int index, int taken, string meaning)
    {
        index += taken;
        return meaning;
    }
}
