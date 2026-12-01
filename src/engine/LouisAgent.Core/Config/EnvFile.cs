using LouisAgent.Composition.Messages;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Agent;
using LouisAgent.Core.Messages;

namespace LouisAgent.Core.Config;

/// <summary>
/// Writes one setting into <c>config/.env</c>, the file every host and container reads, as the usage probe writes
/// the PC's culture. Only that setting's line changes: the rest of the file, its comments and its line endings stay.
/// </summary>
public static class EnvFile
{
    /// <summary>
    /// <c>config/.env</c>, searched for upward from <paramref name="startDirectory"/> as the hosts do; null if none.
    /// </summary>
    public static string? Find(string startDirectory) =>
        FindConfigDirectory(startDirectory) is { } dir && File.Exists(Path.Combine(dir, ".env"))
            ? Path.Combine(dir, ".env")
            : null;

    /// <summary>
    /// Where a host's config is: <c>CONFIG_DIRECTORY</c> when it is told, else the nearest <c>config/</c> folder with
    /// a <c>.env</c> or <c>.env.secrets</c>, searched upward; null if none.
    /// </summary>
    internal static string? FindConfigDirectory(string startDirectory) =>
        FindConfigDirectory(startDirectory, Environment.GetEnvironmentVariable);

    /// <summary>
    /// The same, with the setting read through <paramref name="setting"/>, so a test needs no environment.
    /// </summary>
    internal static string? FindConfigDirectory(string startDirectory, Func<string, string?> setting)
    {
        // Read from the process, never a file: this is what says which files to read.
        if (setting("CONFIG_DIRECTORY") is { Length: > 0 } told) return Path.GetFullPath(told);

        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "config");
            if (File.Exists(Path.Combine(candidate, ".env")) || File.Exists(Path.Combine(candidate, ".env.secrets")))
                return candidate;
        }

        return null;
    }

    /// <summary>
    /// Sets <paramref name="key"/> to <paramref name="value"/> in the file at <paramref name="path"/>, saying whether
    /// a line was there to replace.
    /// </summary>
    public static bool Write(string path, string key, string value, string comment)
    {
        string content = File.ReadAllText(path);
        string updated = SetValue(content, key, value, comment, out bool replaced);
        File.WriteAllText(path, updated);
        return replaced;
    }

    /// <summary>
    /// The text with <c>KEY=value</c>: the first uncommented <c>KEY=</c> line is replaced, else the setting is added
    /// after a blank line and <paramref name="comment"/>. The file's own line ending, CRLF or LF, is kept.
    /// </summary>
    public static string SetValue(string content, string key, string value, string comment, out bool replaced)
    {
        var notAName = new NotASettingNameHoles(key);
        if (!IsSettingName(key))
            throw new ArgumentException(MessageText.Format(ConfigErrorMessage.NotASettingName, notAName), nameof(key));
        if (value.Contains('\n') || value.Contains('\r'))
            throw new ArgumentException(MessageText.Format(ConfigErrorMessage.SettingValueNotOneLine), nameof(value));

        string newline = content.Contains("\r\n") ? "\r\n" : "\n";
        string setting = $"{key}={value}";

        // Line by line, each keeping its own ending, so only that line changes (not a comment that repeats its text).
        List<string> lines = LinesWithEndings(content);
        int at = lines.FindIndex(line => Sets(line, key));
        if (at >= 0)
        {
            string ending = lines[at][lines[at].TrimEnd('\r', '\n').Length..];
            lines[at] = $"{setting}{ending}";
            replaced = true;
            return string.Concat(lines);
        }

        replaced = false;
        string start = content.Length == 0 || content.EndsWith('\n') ? content : $"{content}{newline}";
        string comments = string.Concat(comment.Split('\n').Select(c => $"# {c.TrimEnd('\r')}{newline}"));
        return $"{start}{newline}{comments}{setting}{newline}";
    }

    /// <summary>
    /// A name a host reads from the environment: a letter, then letters, digits and underscores, as
    /// <c>CONFIG_DIRECTORY</c> or <c>Agent__HostCulture</c>.
    /// </summary>
    private static bool IsSettingName(string key) =>
        key.Length > 0 && char.IsAsciiLetter(key[0]) && key.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    /// <summary>Whether the line sets the key: its name, before any spaces and an <c>=</c>, and never a comment.</summary>
    private static bool Sets(string line, string key)
    {
        string text = line.TrimStart(' ', '\t');
        return text.StartsWith(key, StringComparison.Ordinal) &&
               text[key.Length..].TrimStart(' ', '\t').StartsWith('=');
    }

    /// <summary>The text's lines, each with the ending it had, so joining them gives the text back.</summary>
    private static List<string> LinesWithEndings(string content)
    {
        var lines = new List<string>();
        for (int start = 0; start < content.Length;)
        {
            int end = content.IndexOf('\n', start);
            int next = end < 0 ? content.Length : end + 1;
            lines.Add(content[start..next]);
            start = next;
        }

        return lines;
    }
}
