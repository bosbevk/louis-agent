
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Packs.Git.Messages;
using LouisAgent.Packs.Git.Messages.Holes;

namespace LouisAgent.Packs.Git.Running;
/// <summary>
/// The rules a value from the model passes before git runs: our own options come first, then
/// <see cref="EndOfOptions"/>, then the model's values, with paths after <c>--</c>; and a value that names something
/// and starts with <c>-</c> is refused, so a command that takes neither marker is covered too. Free text that is an
/// option's own argument (a <c>-m</c> message, a config value) travels whole, whatever it starts with.
/// </summary>
internal static class GitArguments
{
    /// <summary>The marker after which git reads nothing as an option.</summary>
    public const string EndOfOptions = "--end-of-options";

    /// <summary>A diff-shaped read's own refusals, so a diff shows what git computes itself.</summary>
    public static readonly IReadOnlyList<string> NoDrivers = GitReads.NoDiffPrograms;

    /// <summary>
    /// The refusal for a value that names something and starts with <c>-</c>: git would read it as an option, so it
    /// never runs. Null when the value is fine. Not for free text that is an option's own argument (<c>-m</c>).
    /// </summary>
    public static string? Refused(string parameter, string value)
    {
        var refused = new GitValueRefusedHoles(parameter, value);
        return value.TrimStart().StartsWith('-') ? MessageText.Format(GitToolMessage.GitValueRefused, refused) : null;
    }

    /// <summary>
    /// The refusal for a path that names a secret file, which no tool reads or shows. Null when the file is no
    /// secret.
    /// </summary>
    public static string? RefusedSecret(string parameter, string path)
    {
        var secret = new GitValueRefusedHoles(parameter, path);
        return SensitiveFiles.IsSensitive(path)
            ? MessageText.Format(GitToolMessage.GitSecretFileRefused, secret)
            : null;
    }

    /// <summary>What a diff printed, with each secret file listed and none of its content shown.</summary>
    public static string WithoutSecrets(string patch) =>
        SecretDiffs.Hide(patch, MessageText.Format(GitToolMessage.GitSecretDiffHidden));

    /// <summary>
    /// The refusal for a branch that is really a refspec: neither marker sees one, yet <c>+main</c> forces the push
    /// past <c>force: false</c>, <c>:main</c> deletes the remote's branch and <c>a:b</c> pushes to another ref. A
    /// branch name alone, or nothing, passes; a leading <c>-</c> is refused as elsewhere.
    /// </summary>
    public static string? RefusedRefspec(string parameter, string branch)
    {
        var refspec = new GitRefspecRefusedHoles(parameter, branch);
        return branch.TrimStart().StartsWith('+') || branch.Contains(':')
            ? MessageText.Format(GitToolMessage.GitRefspecRefused, refspec)
            : Refused(parameter, branch);
    }
}
