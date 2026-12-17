using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Languages;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;

/// <summary>
/// A skill's script runs in its language with the call's arguments as JSON on stdin, never in its command line or its
/// environment, within the host's time limit, and what it printed, or why it failed, is the answer the model reads.
/// Each run is told apart as succeeded or not, since a draft is kept only when its example succeeds.
/// </summary>
public class SkillRunnerTests
{
    private static readonly JsonElement Arguments = JsonDocument.Parse("""{ "text": "a b" }""").RootElement;

    /// <summary>A host that lets a skill's script run five seconds, not today's default.</summary>
    private static readonly HostLimits FiveSeconds = new() { SkillScriptTimeout = TimeSpan.FromSeconds(5) };

    /// <summary>The script runs in its skill's language, the arguments on stdin, inside the host's limit.</summary>
    [Test]
    public void TheScript_RunsInItsLanguage_WithTheArgumentsOnStdin()
    {
        (ScriptLanguage Language, string Script, string Input, TimeSpan Limit)? asked = null;
        var runner = new SkillRunner((ScriptLanguage language, string script, string input, TimeSpan limit,
            out string? notInstalled, CancellationToken _) =>
        {
            asked = (language, script, input, limit);
            notInstalled = null;
            return new ProcessRunner.Result(0, "2\n", false);
        }, FiveSeconds);

        var answer = runner.Run(WordCount(), Arguments);

        Assert.That(asked, Is.EqualTo((ScriptLanguage.Python, "/skills/word-count/scripts/count.py",
            Arguments.GetRawText(), TimeSpan.FromSeconds(5))));
        Assert.That(answer, Is.EqualTo(new SkillAnswer(true, "2")));
    }

    /// <summary>A script stopped at the host's limit says that limit.</summary>
    [Test]
    public void AScriptStoppedAtTheLimit_SaysTheHostsLimit()
    {
        var runner = new SkillRunner((ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled,
            CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(0, "oops", TimedOut: true);
        }, FiveSeconds);

        Assert.That(runner.Run(WordCount(), Arguments).Text, Does.Contain("5 seconds"));
    }

    /// <summary>A run that didn't succeed says why, and is told apart from one that did.</summary>
    [TestCase(3, false, null, "[Exit Code 3]")]
    [TestCase(0, true, null, "60 seconds")]
    [TestCase(0, false, "Python isn't installed.", "Python isn't installed.")]
    public void ARunThatFailed_SaysWhy(int exitCode, bool timedOut, string? notInstalledReason, string named)
    {
        var runner = new SkillRunner((ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled,
            CancellationToken _) =>
        {
            notInstalled = notInstalledReason;
            return notInstalledReason is null ? new ProcessRunner.Result(exitCode, "oops", timedOut) : null;
        }, new HostLimits());

        var answer = runner.Run(WordCount(), Arguments);

        Assert.That((answer.Succeeded, answer.Text.Contains(named)), Is.EqualTo((false, true)), answer.Text);
    }

    /// <summary>A run that printed nothing succeeded, and says so rather than answering with nothing.</summary>
    [Test]
    public void ARunThatPrintedNothing_SaysSo()
    {
        var runner = new SkillRunner((ScriptLanguage _, string _, string _, TimeSpan _, out string? notInstalled,
            CancellationToken _) =>
        {
            notInstalled = null;
            return new ProcessRunner.Result(0, "  \n", false);
        }, new HostLimits());

        var answer = runner.Run(WordCount(), Arguments);

        Assert.That((answer.Succeeded, answer.Text), Is.EqualTo((true, answer.Text)));
        Assert.That(answer.Text, Does.Contain("word-count"));
    }

    /// <summary>A skill as the reader gives it, its script a Python file.</summary>
    private static Skill WordCount() => new("word-count", "Counts words.", "", "/skills/word-count",
        "/skills/word-count/scripts/count.py", ScriptLanguage.Python,
        new SkillParameters(Arguments, new Dictionary<string, SkillParameterType>(), []), SkillState.Approved);
}
