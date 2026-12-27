using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Git;

namespace LouisAgent.Abstractions.Tools.Git;

/// <summary>
/// What git's configuration has it do by itself: the programs it would run, which a read turns off, and the files it
/// reads for itself, none of which may be a secret. Whoever runs git lists them first.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
/// <seealso href="https://git-scm.com/docs/git-config">Git: the configuration</seealso>
public sealed class GitSettings
{
    /// <summary>
    /// Every key that names a program a filter or diff driver runs: a filter's clean, smudge and process, and a diff
    /// driver's textconv and command, as git's extended regular expression. <c>filter.a.clean</c> and
    /// <c>diff.my.driver.textconv</c> match; <c>merge.a.driver</c> and <c>filter.a.required</c> don't.
    /// </summary>
    public const string ProgramKeys = @"^(filter\..+\.(clean|smudge|process)|diff\..+\.(textconv|command))$";

    /// <summary>
    /// Every key checked for the file it names. <c>mailmap.file</c> and <c>includeif.gitdir:/a/.path</c> match;
    /// <c>core.excludesfile</c> doesn't.
    /// </summary>
    public const string FileKeys =
        @"^(blame\.ignorerevsfile|core\.attributesfile|mailmap\.(file|blob)|include\.path|includeif\..+\.path)$";

    /// <summary>The key whose value names a file inside a commit, and not one on the disk.</summary>
    private const string InACommit = "mailmap.blob";

    /// <summary>What git takes off a path before it reads it: the file may be missing.</summary>
    private const string MayBeMissing = ":(optional)";

    /// <summary>How many links one file name may lead through, as many as Linux follows.</summary>
    private const int MostLinks = 40;

    /// <summary>Git's exit code from <c>config --get-regexp</c> when no key matches.</summary>
    private const int NoKeyMatches = 1;

    /// <summary>
    /// The files git reads with no setting at all. Their names are no secret's, but one may be a link to a secret.
    /// </summary>
    private static readonly IReadOnlyList<Setting> Defaults =
    [
        new("blame.ignorerevsfile, by default .git-blame-ignore-revs,", ".git-blame-ignore-revs"),
        new("core.attributesfile, beside .git/info/attributes,", ".git/info/attributes"),
    ];

    private readonly IReadOnlyList<Setting> _settings;

    private GitSettings(IReadOnlyList<Setting> settings) => _settings = settings;

    /// <summary>The arguments that list the settings, each a key, a line break and its value, ended by a NUL.</summary>
    public static IReadOnlyList<string> Listing { get; } =
        ["config", "--null", "--get-regexp", $"{ProgramKeys}|{FileKeys}"];

    /// <summary>
    /// Each driver program git listed, passed empty, so it has nothing to run. Git splits <c>--config-env</c> at its
    /// last <c>=</c>, so a driver whose name holds one is blanked too, where <c>-c</c> would split inside the name.
    /// </summary>
    public IEnumerable<string> BlankedPrograms =>
        _settings.Where(setting => !NamesAFile(setting.Key))
            .Select(setting => $"--config-env={setting.Key}={GitReads.EmptyValue}");

    /// <summary>Reads what git listed, when it listed every key or said plainly that none is set.</summary>
    public static bool TryRead(int exitCode, string listed, out GitSettings settings)
    {
        settings = new GitSettings(listed.Split('\0').Where(entry => entry.Trim().Length > 0).Select(Read).ToList());
        return exitCode == 0 || (exitCode == NoKeyMatches && settings._settings.Count == 0);
    }

    /// <summary>
    /// Why git may not run in this folder: a setting, or git by default, has it read a secret file. Null when none
    /// does.
    /// </summary>
    public string? RefusalFor(string folder)
    {
        var files = _settings.Where(setting => NamesAFile(setting.Key)).Concat(Defaults);
        if (files.FirstOrDefault(setting => NamesASecret(setting, folder)) is not { } secret) return null;

        var named = new GitSettingNamesSecretHoles(secret.Key);
        return MessageText.Format(ToolMessage.GitSettingNamesSecret, named);
    }

    /// <summary>One entry of the list: the key up to its line break, and the value after it.</summary>
    private static Setting Read(string entry)
    {
        string[] parts = entry.Trim().Split('\n', 2);
        return new Setting(parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : "");
    }

    /// <summary>The key names a file, and not a program; git lists a key's own words in small letters.</summary>
    private static bool NamesAFile(string key) =>
        key is "blame.ignorerevsfile" or "core.attributesfile" or "mailmap.file" or InACommit or "include.path"
        || key.StartsWith("includeif.", StringComparison.Ordinal);

    /// <summary>The file a setting names is a secret, or could be one.</summary>
    private static bool NamesASecret(Setting setting, string folder)
    {
        // Inside a commit a file is named after a colon; without one it is a hash or a tag, which could be any file's.
        if (setting.Key == InACommit && setting.Value.Length > 0 && !setting.Value.Contains(':')) return true;

        string path = setting.Value.StartsWith(MayBeMissing, StringComparison.Ordinal)
            ? setting.Value[MayBeMissing.Length..]
            : setting.Value;
        return path.Split(':').Any(SensitiveFiles.IsSensitive)
            || Places(folder).Any(place => LeadsToASecret(path, place));
    }

    /// <summary>
    /// Where a relative path can start: the folder git runs in and each above it, up to the repository's own, and the
    /// <c>.git</c> there, which holds its configuration.
    /// </summary>
    private static IEnumerable<string> Places(string folder)
    {
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            yield return at.FullName;
            string configuration = Path.Combine(at.FullName, ".git");
            if (!Path.Exists(configuration)) continue;
            yield return configuration;
            yield break;
        }
    }

    /// <summary>The path, or a link it leads through, has a secret file's name.</summary>
    private static bool LeadsToASecret(string path, string folder)
    {
        string at = Path.GetFullPath(path, folder);
        for (int link = 0; link < MostLinks; link++)
        {
            if (SensitiveFiles.IsSensitive(at)) return true;
            if (new FileInfo(at).LinkTarget is not { } target) return false;
            at = Path.GetFullPath(target, Path.GetDirectoryName(at) ?? folder);
        }

        // More links than any system follows: where they lead isn't known.
        return true;
    }

    /// <summary>One setting: its key as git lists it, and its value.</summary>
    private sealed record Setting(string Key, string Value);
}
