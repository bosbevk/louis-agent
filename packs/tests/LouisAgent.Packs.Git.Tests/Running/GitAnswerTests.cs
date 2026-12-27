using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git.Tests.Running;

/// <summary>
/// A diff's answer lists a secret file and shows none of it, however git ended and wherever the answer is cut, and
/// the exit code, git's reason and the notice of a cut stand outside the patch.
/// </summary>
public class GitAnswerTests
{
    /// <summary>How long an answer may be before it is cut.</summary>
    private const int Limit = 12_000;

    /// <summary>A secret file's part of a patch, with a made-up value.</summary>
    private const string Secret =
        "diff --git a/config/.env b/config/.env\n--- a/config/.env\n+++ b/config/.env\n@@ -1 +1 @@\n-K=made-up\n+K=made-up\n";

    /// <summary>What is left of it.</summary>
    private const string Hidden =
        "diff --git a/config/.env b/config/.env\n(changes not shown: a secret file, or a name that can't be read)\n";

    /// <summary>An ordinary file's part of a patch.</summary>
    private const string Plain = "diff --git a/z.txt b/z.txt\n--- a/z.txt\n+++ b/z.txt\n@@ -1 +1 @@\n-one\n+two\n";

    /// <summary>A diff that failed says its code and git's reason, then as much of the patch as git wrote.</summary>
    [Test]
    public void AFailedDiff_SaysWhy_AndHidesTheSecret()
    {
        var failed = new ProcessRunner.Result(128, Secret, TimedOut: false)
        {
            Error = "fatal: unable to read 5626abf\n"
        };

        Assert.That(Lines(GitAnswer.OfPatch(failed)),
            Is.EqualTo($"[Exit Code 128] fatal: unable to read 5626abf\n{Hidden}".Trim()));
    }

    /// <summary>A diff that ran out of time says only that, whatever git had written.</summary>
    [Test]
    public void ADiffOutOfTime_ShowsNothingOfThePatch()
    {
        var stopped = new ProcessRunner.Result(-1, Secret, TimedOut: true);

        Assert.That(GitAnswer.OfPatch(stopped), Is.EqualTo("[Timeout] Git command exceeded 30s limit."));
    }

    /// <summary>A file's part of a patch goes on past a lone carriage return.</summary>
    [Test]
    public void ALoneCarriageReturn_StartsNoFile()
    {
        var ended = new ProcessRunner.Result(0,
            $"{Secret}+A=1\rdiff --git a/plain.txt b/plain.txt\r--- a/plain.txt\rKEY=made-up\n{Plain}", TimedOut: false);

        Assert.That(Lines(GitAnswer.OfPatch(ended)), Is.EqualTo($"{Hidden}{Plain}".Trim()));
    }

    /// <summary>
    /// An answer over the limit is cut there and says so, whether the limit falls in the secret's first line, in the
    /// words that stand for its content, or in the ordinary file after it.
    /// </summary>
    [Test]
    public void AnAnswerOverTheLimit_IsCut_AndSaysSo([Range(1, 121, 10)] int fromTheSecret)
    {
        string before = Filled(Limit - fromTheSecret);
        var ended = new ProcessRunner.Result(0, $"{before}{Secret}{Plain}{new string('x', Limit)}\n", TimedOut: false);

        string answer = GitAnswer.OfPatch(ended);

        Assert.That(answer, Does.Match(@"\n\.\.\. \[truncated \d+ chars\]$").And.Not.Contain("made-up"));
        Assert.That(answer, Does.StartWith("diff --git a/a.txt").And.Length.LessThan(Limit + 100));
    }

    /// <summary>Git's warnings come before the patch, so a cut leaves them.</summary>
    [Test]
    public void AWarning_StaysBesideTheDiff()
    {
        var ended = new ProcessRunner.Result(0, Plain, TimedOut: false) { Error = "warning: LF will be replaced\n" };

        Assert.That(Lines(GitAnswer.OfPatch(ended)), Is.EqualTo($"warning: LF will be replaced\n{Plain}".Trim()));
    }

    /// <summary>An ordinary file's part of a patch that is exactly this long as the answer holds it.</summary>
    private static string Filled(int length)
    {
        const string header = "diff --git a/a.txt b/a.txt\n--- /dev/null\n+++ b/a.txt\n@@ -0,0 +1 @@\n+";
        int breaks = (header.Count(c => c == '\n') + 1) * Environment.NewLine.Length;
        return $"{header}{new string('x', length - header.Replace("\n", "").Length - breaks)}\n";
    }

    /// <summary>The answer with one kind of line end, whatever this machine's is.</summary>
    private static string Lines(string answer) => answer.Replace("\r\n", "\n");
}
