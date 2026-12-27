using System.Text;
using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Processes;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Messages;
using LouisAgent.Packs.Git.Messages.Holes;

namespace LouisAgent.Packs.Git.Running;

/// <summary>What the model is told of how a git command ended: what git printed, or why it failed.</summary>
internal static class GitAnswer
{
    /// <summary>A command's answer, cut to a size the model can read.</summary>
    /// <param name="result">How git ended.</param>
    /// <param name="whenEmpty">
    /// The git toolset's own text for when git printed nothing; null for <c>ToolMessage.SucceededNoOutput</c>.
    /// </param>
    public static string Of(ProcessRunner.Result result, GitToolMessage? whenEmpty = null)
    {
        var tooSlow = new GitTimeoutHoles((int)GitRunner.RunTimeout.TotalSeconds);
        if (result.TimedOut) return MessageText.Format(GitToolMessage.GitTimeout, tooSlow);

        var failed = new ExitCodeHoles(result.ExitCode, result.Output.Trim());
        if (result.ExitCode != 0) return MessageText.Format(ToolMessage.ExitCode, failed).Trim();
        if (!string.IsNullOrWhiteSpace(result.Output)) return ProcessRunner.Truncate(result.Output.Trim());
        return whenEmpty is { } own ? MessageText.Format(own) : MessageText.Format(ToolMessage.SucceededNoOutput);
    }

    /// <summary>A diff's answer, with each secret file listed and none of its content shown.</summary>
    /// <param name="result">How git ended, its two outputs apart and exactly as git wrote them.</param>
    public static string OfPatch(ProcessRunner.Result result)
    {
        // A patch is filtered before anything else is done to it.
        string patch = SecretDiffs.Hide(result.Output, MessageText.Format(GitToolMessage.GitSecretDiffHidden));
        return Of(result with { Output = WithOwnLineEnds($"{result.Error}{patch}") });
    }

    /// <summary>The text with this machine's line ends, as every other git answer has them.</summary>
    private static string WithOwnLineEnds(string text)
    {
        var lines = new StringBuilder(text.Length);
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line) lines.AppendLine(line);
        return lines.ToString();
    }
}
