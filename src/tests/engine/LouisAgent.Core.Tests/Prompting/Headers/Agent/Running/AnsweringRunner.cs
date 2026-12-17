using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Languages;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;

/// <summary>A skill runner that starts no process: every script prints this and ends cleanly.</summary>
internal static class AnsweringRunner
{
    /// <summary>A runner whose every script answers this text.</summary>
    public static SkillRunner Of(string output) => new(
        (ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled, CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(0, output, false);
        }, new HostLimits());
}
