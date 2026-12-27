using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Packs.Git.Messages;
using LouisAgent.Packs.Git.Messages.Holes;

namespace LouisAgent.Packs.Git.Running;

/// <summary>
/// The one way git runs: each argument separate, in the workspace or the folder ACP set
/// (<c>AGENT_WORKING_DIRECTORY</c>), 30 seconds at most, with no optional lock, and never while a setting of git's
/// names a secret file. A read goes through <see cref="Read"/>, a diff through <see cref="ReadPatch"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public sealed class GitRunner(string workspaceRoot, ChildAccount account)
{
    /// <summary>How long listing the configuration may take.</summary>
    private static readonly TimeSpan ConfigTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long one git command may take: 30 seconds.</summary>
    internal static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Where the tools run.</summary>
    private string Folder => Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") ?? workspaceRoot;

    /// <summary>Runs git with these arguments and gives back what it said, or why it failed.</summary>
    /// <param name="args">Git's arguments, each one its own.</param>
    /// <param name="whenEmpty">
    /// The git toolset's own text for when git printed nothing; null for <c>ToolMessage.SucceededNoOutput</c>.
    /// </param>
    public string Run(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null) =>
        TryReadSettings(out _, out string refusal) ? GitAnswer.Of(Git(args), whenEmpty) : refusal;

    /// <summary>
    /// Runs a git read with every program the repository could name turned off, so the read stays a read; when git's
    /// configuration can't be listed, the read doesn't run.
    /// </summary>
    /// <param name="args">The read's own arguments, after git's options.</param>
    /// <param name="whenEmpty">As for <see cref="Run"/>.</param>
    public string Read(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null) =>
        TryReadSettings(out var settings, out string refusal)
            ? GitAnswer.Of(Git(AsRead(settings, args)), whenEmpty)
            : refusal;

    /// <summary>
    /// Reads a diff as <see cref="Read"/> reads anything, with no secret file's content in the answer.
    /// </summary>
    /// <param name="args">The diff's own arguments, after git's options.</param>
    public string ReadPatch(IReadOnlyList<string> args) =>
        TryReadSettings(out var settings, out string refusal)
            ? GitAnswer.OfPatch(GitApart(AsRead(settings, args), RunTimeout))
            : refusal;

    /// <summary>
    /// What the configuration has git do by itself, when git could list it and none of it is a secret file to read;
    /// otherwise why git doesn't run.
    /// </summary>
    private bool TryReadSettings(out GitSettings settings, out string refusal)
    {
        // Watched apart from the call: listing changes nothing, so one cut off says nothing of how far the call got.
        using var listing = EffectOutcome.Watch();
        var listed = GitApart(GitSettings.Listing, ConfigTimeout);
        bool wasRead = GitSettings.TryRead(listed.ExitCode, listed.Output, out settings);

        var unreadable = new GitConfigUnreadableHoles(listed.Error.Trim());
        refusal = wasRead
            ? settings.RefusalFor(Folder) ?? ""
            : MessageText.Format(GitToolMessage.GitConfigUnreadable, unreadable);
        return refusal.Length == 0;
    }

    /// <summary>
    /// The arguments of a read: each driver program the configuration names, passed empty, then the read's own.
    /// </summary>
    private static string[] AsRead(GitSettings settings, IReadOnlyList<string> args) =>
        [.. GitReads.Switches, .. settings.BlankedPrograms, .. args];

    /// <summary>Git with these arguments, its two outputs together, line by line as they came.</summary>
    private ProcessRunner.Result Git(IReadOnlyList<string> args) =>
        ProcessRunner.Run("git", args, Folder, RunTimeout, account, environment: GitReads.Environment);

    /// <summary>Git with these arguments, its two outputs apart and exactly as it wrote them.</summary>
    private ProcessRunner.Result GitApart(IReadOnlyList<string> args, TimeSpan timeout)
    {
        var start = ProcessRunner.CreateStartInfo("git", args, Folder, account, GitReads.Environment);
        start.RedirectStandardInput = true;
        // A tool answers when git is done, so its thread waits here; nothing in the run needs that thread back.
        return ProcessRunner.RunApartAsync(start, timeout).GetAwaiter().GetResult();
    }
}
