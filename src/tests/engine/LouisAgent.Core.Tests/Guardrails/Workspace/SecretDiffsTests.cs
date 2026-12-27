using LouisAgent.Abstractions.Guardrails.Workspace;

namespace LouisAgent.Core.Tests.Guardrails.Workspace;

/// <summary>
/// A patch of several files shows a secret file's first line and none of its content, whichever header git wrote for
/// it, for a tool and for the web app alike; every other file's part comes back as git wrote it. The patches are
/// git's own, with made-up values.
/// </summary>
public class SecretDiffsTests
{
    private const string Instead = "(secret file: not shown)\n";

    /// <summary>What an ordinary file's part of a patch looks like.</summary>
    private const string Plain =
        "diff --git a/readme.md b/readme.md\n--- a/readme.md\n+++ b/readme.md\n@@ -1 +1,2 @@\n Hello\n+World\n";

    /// <summary>A secret file stays listed in the patch, but none of its content does.</summary>
    [Test]
    public void Hide_KeepsASecretFilesLine_ButNotItsContent()
    {
        string patch = SecretDiffs.Hide(
            "diff --git a/src/a.cs b/src/a.cs\n+code\ndiff --git a/config/.env b/config/.env\n+SECRET=1\n", Instead);

        Assert.That(patch, Does.Contain("+code"));
        Assert.That(patch, Does.Contain($"diff --git a/config/.env b/config/.env\n{Instead}"));
        Assert.That(patch, Does.Not.Contain("SECRET"));
    }

    /// <summary>A secret file that is the last of the patch, or the only one, is hidden too.</summary>
    [Test]
    public void Hide_ASecretFileAlone_KeepsOnlyItsLine()
    {
        string patch = SecretDiffs.Hide("diff --git a/signing.key b/signing.key\n-old\n+new\n", Instead);

        Assert.That(patch, Is.EqualTo($"diff --git a/signing.key b/signing.key\n{Instead}"));
    }

    /// <summary>Every header git writes for a secret file, with the lines that follow it up to its content.</summary>
    private static IEnumerable<TestCaseData> SecretHeaders() =>
    [
        Header("a conflict", "diff --cc config/.env",
            "index 7fd31b8,6fc102f..0000000\n--- a/config/.env\n+++ b/config/.env\n@@@ -7,4 -7,4 +7,8 @@@\n"),
        Header("a merge", "diff --combined credentials.json",
            "index 7fd31b8,6fc102f..0000000\n--- a/credentials.json\n+++ b/credentials.json\n@@@ -1 -1 +1 @@@\n"),
        Header("a quoted conflict", "diff --cc \"\\303\\274/.env\"",
            "index 7fd31b8,6fc102f..0000000\n--- \"a/\\303\\274/.env\"\n+++ \"b/\\303\\274/.env\"\n@@@ -1 -1 +1 @@@\n"),
        Header("a merge that knows an old name", "diff --cc plain.txt",
            "index 7fd31b8,6fc102f..0000000\n--- a/plain.txt\n--- a/credentials.json\n+++ b/plain.txt\n"),
        Header("quoted names", "diff --git \"a/\\303\\274/.env\" \"b/\\303\\274/.env\"",
            "index 84816bd..e419fd7 100644\n--- \"a/\\303\\274/.env\"\n+++ \"b/\\303\\274/.env\"\n@@ -1 +1 @@\n"),
        Header("a quoted name with a quote and a space", "diff --git \"a/x \\\"y\\\"/.env\" \"b/x \\\"y\\\"/.env\"",
            "--- \"a/x \\\"y\\\"/.env\"\t\n+++ \"b/x \\\"y\\\"/.env\"\t\n@@ -1 +1 @@\n"),
        Header("renamed to a plain name", "diff --git a/config/.env b/with space.txt",
            "rename from config/.env\nrename to with space.txt\n--- a/config/.env\n+++ b/with space.txt\t\n"),
        Header("renamed from a plain name", "diff --git a/plain.txt b/credentials.json",
            "rename from plain.txt\nrename to credentials.json\n--- a/plain.txt\n+++ b/credentials.json\n@@ -1 +1 @@\n"),
        Header("renamed from a quoted name", "diff --git \"a/\\303\\274/.env\" b/plain.txt",
            "similarity index 89%\nrename from \"\\303\\274/.env\"\nrename to plain.txt\n"),
        Header("renamed to a quoted name", "diff --git a/credentials.json \"b/\\303\\274.txt\"",
            "similarity index 89%\nrename from credentials.json\nrename to \"\\303\\274.txt\"\n"),
        Header("copied to a plain name", "diff --git a/config/.env b/copy.txt",
            "similarity index 88%\ncopy from config/.env\ncopy to copy.txt\nindex 84816bd..c84da2f 100644\n"),
        Header("new", "diff --git a/credentials.json b/credentials.json",
            "new file mode 100644\nindex 0000000..84816bd\n--- /dev/null\n+++ b/credentials.json\n@@ -0,0 +1 @@\n"),
        Header("deleted", "diff --git a/credentials.json b/credentials.json",
            "deleted file mode 100644\nindex 84816bd..0000000\n--- a/credentials.json\n+++ /dev/null\n@@ -1 +0,0 @@\n"),
        Header("a folder that reads as the middle", "diff --git a/x b/credentials.json b/x b/credentials.json",
            "index 84816bd..e419fd7 100644\n--- a/x b/credentials.json\t\n+++ b/x b/credentials.json\t\n@@ -1 +1 @@\n"),
        Header("no prefix", "diff --git credentials.json credentials.json",
            "index 84816bd..e419fd7 100644\n--- credentials.json\n+++ credentials.json\n@@ -1 +1 @@\n"),
        Header("mnemonic prefixes", "diff --git i/credentials.json w/credentials.json",
            "index 84816bd..e419fd7 100644\n--- i/credentials.json\n+++ w/credentials.json\n@@ -1 +1 @@\n"),
        Header("a prefix of someone's own", "diff --git from/the/credentials.json b/credentials.json",
            "index 84816bd..e419fd7 100644\n--- from/the/credentials.json\n+++ b/credentials.json\n@@ -1 +1 @@\n"),
        Header("a prefix of someone's own before a space",
            "diff --git from/the/x y/credentials.json b/x y/credentials.json",
            "--- from/the/x y/credentials.json\t\n+++ b/x y/credentials.json\t\n@@ -1 +1 @@\n"),
        Header("in colour","\u001b[1mdiff --git a/credentials.json b/credentials.json\u001b[m",
            "\u001b[1m--- a/credentials.json\u001b[m\n\u001b[1m+++ b/credentials.json\u001b[m\n"),
    ];

    /// <summary>
    /// Alone, first, or between two ordinary files, a secret's first line is all that is left of its part, with
    /// either of the line ends a patch comes with.
    /// </summary>
    [TestCaseSource(nameof(SecretHeaders))]
    public void Hide_ASecretFile_WhicheverHeaderGitWrote_KeepsOnlyItsFirstLine(string first, string rest)
    {
        string section = $"{first}\n{rest}-SECRET=1\n+SECRET=2\n";
        string hidden = $"{first}\n{Instead}";

        Assert.Multiple(() =>
        {
            Assert.That(SecretDiffs.Hide(section, Instead), Is.EqualTo(hidden), "alone");
            Assert.That(SecretDiffs.Hide($"{Plain}{section}{Plain}", Instead), Is.EqualTo($"{Plain}{hidden}{Plain}"),
                "between two ordinary files");
            Assert.That(SecretDiffs.Hide(WithCrLf($"{section}{Plain}"), WithCrLf(Instead)),
                Is.EqualTo(WithCrLf($"{hidden}{Plain}")), "with CRLF");
        });
    }

    /// <summary>A part whose header can't be read could be any file's, so its content is hidden.</summary>
    [TestCase("diff --git a/one.txt b/two.txt", "", TestName = "Hide_TwoNamesThatDisagree_Unexplained")]
    [TestCase("diff --git a/one.txt", "", TestName = "Hide_AHeaderCutShort")]
    [TestCase("diff --git ", "", TestName = "Hide_AHeaderWithNoName")]
    [TestCase("diff --cc ", "", TestName = "Hide_AConflictWithNoName")]
    [TestCase("diff --git \"a/one.txt \"b/one.txt\"", "", TestName = "Hide_AQuoteThatNeverCloses")]
    [TestCase("diff --cc \"one.txt", "", TestName = "Hide_AConflictsQuoteThatNeverCloses")]
    [TestCase("diff --cc \"one\\q.txt\"", "", TestName = "Hide_AnEscapeGitDoesntWrite")]
    [TestCase("diff --cc \"one\\9.txt\"", "", TestName = "Hide_ANumberThatIsNoByte")]
    [TestCase("diff --cc \"one\\30\"", "", TestName = "Hide_AByteCutShort")]
    [TestCase("diff --cc \"one.txt\" more", "", TestName = "Hide_WordsAfterAConflictsName")]
    [TestCase("diff --git a/one.txt b/one.txt", "rename from \"one\n", TestName = "Hide_AnOldNameThatCantBeRead")]
    [TestCase("diff --strange one.txt", "", TestName = "Hide_AKindOfDiffNobodyKnows")]
    [TestCase("diff --git a/one.txt b/two.txt", "--- /dev/null\n+++ /dev/null\n@@ -0,0 +1 @@\n",
        TestName = "Hide_NameLinesThatNameNoFile")]
    [TestCase("diff --cc /dev/null", "", TestName = "Hide_AConflictOfNoFile")]
    public void Hide_AHeaderItCantRead(string first, string rest) =>
        Assert.That(SecretDiffs.Hide($"{Plain}{first}\n{rest}+SECRET=1\n{Plain}", Instead),
            Is.EqualTo($"{Plain}{first}\n{Instead}{Plain}"));

    /// <summary>A patch with no secret in it comes back byte for byte, whatever its headers and lines hold.</summary>
    [TestCase("diff --git a/a.cs b/a.cs\n+diff --git a/.env b/.env\ndiff --git a/b.cs b/b.cs\n-old\n",
        TestName = "Hide_AHeaderInsideAFilesContent")]
    [TestCase("diff --git a/a.cs b/a.cs\n--- a/a.cs\n+++ b/a.cs\n@@ -1,2 +1,2 @@\n--- a/.env\n+++ b/.env\n",
        TestName = "Hide_ContentThatLooksLikeANameLine")]
    [TestCase("commit f8b201b\n\n    diff --git a/.env b/.env\n\ndiff --git a/b.cs b/b.cs\n-old\n",
        TestName = "Hide_AHeaderInsideACommitMessage")]
    [TestCase("diff --cc a.cs\nindex 1,2..0\n--- a/a.cs\n+++ b/a.cs\n@@@ -1 -1 +1,5 @@@\n++<<<<<<< HEAD\n",
        TestName = "Hide_AnOrdinaryConflict")]
    [TestCase("diff --git \"a/\\303\\274.txt\" \"b/\\303\\274.txt\"\n--- \"a/\\303\\274.txt\"\n@@ -1 +1 @@\n+x\n",
        TestName = "Hide_AnOrdinaryQuotedName")]
    [TestCase("diff --git a/a.txt b/b c.txt\nsimilarity index 90%\nrename from a.txt\nrename to b c.txt\n+x\n",
        TestName = "Hide_AnOrdinaryRename")]
    [TestCase("diff --git a/how to use .env files.txt b/how to use .env files.txt\nnew file mode 100644\n+x\n",
        TestName = "Hide_ANameThatMentionsASecret")]
    [TestCase("diff --git a/x b/.env b/a.txt b/x b/.env b/a.txt\n--- /dev/null\n+++ b/x b/.env b/a.txt\t\n+x\n",
        TestName = "Hide_AFolderNamedLikeASecret")]
    [TestCase("diff --git a/config/.env.example b/config/.env.example\n+KEY=\n",
        TestName = "Hide_ATemplate")]
    [TestCase("diff --git a/run.sh b/run.sh\nold mode 100644\nnew mode 100755\n", TestName = "Hide_AModeAlone")]
    [TestCase("diff --git a/a.png b/a.png\nindex 1..2 100644\nBinary files a/a.png and b/a.png differ\n",
        TestName = "Hide_AnOrdinaryBinary")]
    [TestCase("diff --git a/a.cs b/a.cs\n+x", TestName = "Hide_NoLineBreakAtTheEnd")]
    [TestCase("\u001b[1mdiff --git a/a.cs b/a.cs\u001b[m\n\u001b[32m+\u001b[m\u001b[32mx\u001b[m\n",
        TestName = "Hide_AnOrdinaryFileInColour")]
    [TestCase("", TestName = "Hide_Nothing")]
    public void Hide_APatchWithNoSecret_ComesBackWhole(string patch)
    {
        Assert.That(SecretDiffs.Hide(patch, Instead), Is.EqualTo(patch));
        Assert.That(SecretDiffs.Hide(WithCrLf(patch), Instead), Is.EqualTo(WithCrLf(patch)));
    }

    /// <summary>Text that is no patch, such as git's own error or a log, comes back as it was.</summary>
    [TestCase("fatal: not a git repository")]
    [TestCase("f8b201b Read the .env file\nc75e3bc diff --git a/.env b/.env\n")]
    [TestCase("[Exit Code 128] fatal: bad revision 'x'\n")]
    [TestCase("* Unmerged path config/.env\n")]
    public void Hide_TextThatIsNoPatch_ComesBackWhole(string text) =>
        Assert.That(SecretDiffs.Hide(text, Instead), Is.EqualTo(text));

    /// <summary>One header git writes for a secret file, named for when it writes it.</summary>
    private static TestCaseData Header(string when, string first, string rest) =>
        new TestCaseData(first, rest).SetArgDisplayNames(when);

    /// <summary>The text as a program on Windows hands it over, every line ending in CRLF.</summary>
    private static string WithCrLf(string text) => text.Replace("\n", "\r\n");
}
