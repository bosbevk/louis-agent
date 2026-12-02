
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Messages;
using LouisAgent.Packs.Git.Messages.Holes;
using static LouisAgent.Packs.Git.Running.GitArguments;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git;
/// <summary>
/// The git toolset's configuration, one of its five classes. <c>SetConfig</c> sets only <c>user.name</c> and
/// <c>user.email</c>: other keys (core.fsmonitor, core.sshCommand, core.hooksPath, alias.*) make git run commands.
/// </summary>
public sealed class GitConfigTools(GitRunner git)
{
    /// <summary>The only keys SetConfig sets: the others can make git run a command.</summary>
    private static readonly string[] ConfigKeysAllowed = ["user.name", "user.email"];

    /// <summary>One config value, or all of them.</summary>
    [Description(
        "Read git configuration values (git config). With no key, returns the full configuration list (git config --list); with a key such as user.name, returns just that value. Read-only; use SetConfig to change user.name or user.email.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetConfig(
        [Description("Config key (e.g., 'user.name'); if empty, shows all config")]
        string key = "")
    {
        if (string.IsNullOrWhiteSpace(key)) return git.Read(["config", "--list"]);
        return Refused(nameof(key), key) ?? git.Read(["config", "--get", EndOfOptions, key]);
    }

    /// <summary>
    /// Sets the repository's user name or email, and no other key, since others can make git run commands.
    /// </summary>
    [Description(
        "Set user.name or user.email in the repository's local config (git config), so commits from this workspace carry that identity. Only those two keys: others (core.fsmonitor, core.sshCommand, core.hooksPath, alias.*) can make git run commands, so they are refused. Use GetConfig first to check the current value before overwriting it.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string SetConfig(
        [Description("Config key: user.name or user.email")]
        string key,
        [Description("Config value")] string value)
    {
        string name = key.Trim();
        var refused = new GitConfigKeyRefusedHoles(key, string.Join(" and ", ConfigKeysAllowed));
        if (!ConfigKeysAllowed.Contains(name, StringComparer.OrdinalIgnoreCase))
            return MessageText.Format(GitToolMessage.GitConfigKeyRefused, refused);
        return git.Run(["config", EndOfOptions, name.ToLowerInvariant(), value]);
    }
}
