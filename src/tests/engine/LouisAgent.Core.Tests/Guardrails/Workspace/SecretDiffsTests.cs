using LouisAgent.Abstractions.Guardrails.Workspace;

namespace LouisAgent.Core.Tests.Guardrails.Workspace;

/// <summary>
/// A patch of several files shows a secret file's line and none of its content, for a tool and for the web app
/// alike; every other file's part comes back as git wrote it.
/// </summary>
public class SecretDiffsTests
{
    private const string Instead = "(secret file: not shown)\n";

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

    /// <summary>
    /// A patch with no secret file comes back as it was, a line of content that looks like a file's start included.
    /// </summary>
    [Test]
    public void Hide_APatchWithNoSecret_ComesBackWhole()
    {
        const string patch = "diff --git a/a.cs b/a.cs\n+diff --git a/.env b/.env\ndiff --git a/b.cs b/b.cs\n-old\n";

        Assert.That(SecretDiffs.Hide(patch, Instead), Is.EqualTo(patch));
    }

    /// <summary>Text that is no patch, such as git's own error, comes back as it was.</summary>
    [Test]
    public void Hide_TextThatIsNoPatch_ComesBackWhole()
    {
        const string error = "fatal: not a git repository";

        Assert.That(SecretDiffs.Hide(error, Instead), Is.EqualTo(error));
    }
}
