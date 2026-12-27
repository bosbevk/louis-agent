using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts.Git.Output;
using LouisAgent.Api.Endpoints.Git.Output;
using LouisAgent.Api.Messages;
using LouisAgent.Core.Messages;

namespace LouisAgent.Api.Tests.Endpoints.Git.Output;

/// <summary>
/// Git's formats are pure logic, so they have their own tests (CL20 step 4, ADR 0034). These pin what the parser did
/// inside the endpoints before it moved.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0034-code-a-person-can-maintain.md">ADR 0034: code a person can maintain</seealso>
public class GitOutputParserTests
{
    /// <summary>
    /// A change, an untracked file and a rename each come out as their file, with what's staged and not.
    /// </summary>
    [Test]
    public void ParseStatus_ReadsChangesUntrackedAndRenames()
    {
        var files = GitOutputParser.ParseStatus(" M src/a.cs\0?? new file.txt\0R  b.txt\0a.txt\0");

        Assert.That(files,
            Is.EqualTo(new[]
            {
                new GitFileStatus("src/a.cs", null, " ", "M"), new GitFileStatus("new file.txt", null, "?", "?"),
                new GitFileStatus("b.txt", "a.txt", "R", " "),
            }));
        Assert.That(files[0].Unstaged, Is.True);
        Assert.That(files[0].Staged, Is.False);
        Assert.That(files[1].Untracked, Is.True);
        Assert.That(files[2].Staged, Is.True);
        Assert.That(files[2].Unstaged, Is.False);
    }

    /// <summary>Nothing changed, nothing listed.</summary>
    [Test]
    public void ParseStatus_OfNothing_IsEmpty() => Assert.That(GitOutputParser.ParseStatus(""), Is.Empty);

    /// <summary>A commit's refs lose the "HEAD ->" and a bare HEAD, and its parents are listed.</summary>
    [Test]
    public void ParseCommits_ReadsRefsAndParents_AndDropsABareHead()
    {
        const char field = '\x1f', record = '\x1e';
        string first = string.Join(field, "full", "short", "Louis", "2026-10-25T09:00:00+02:00", "subject",
            "HEAD -> main, origin/main, tag: v1", "p1 p2");
        string second = string.Join(field, "f2", "s2", "A", "2026-10-24T08:00:00+02:00", "s", "HEAD", "");
        string output = $"{first}{record}\n{second}{record}\n";

        var commits = GitOutputParser.ParseCommits(output);

        Assert.That(commits, Has.Count.EqualTo(2));
        Assert.That(commits[0].Sha, Is.EqualTo("full"));
        Assert.That(commits[0].ShortSha, Is.EqualTo("short"));
        Assert.That(commits[0].Author, Is.EqualTo("Louis"));
        Assert.That(commits[0].Date, Is.EqualTo("2026-10-25T09:00:00+02:00"));
        Assert.That(commits[0].Subject, Is.EqualTo("subject"));
        Assert.That(commits[0].Refs, Is.EqualTo(new[] { "main", "origin/main", "tag: v1" }));
        Assert.That(commits[0].Parents, Is.EqualTo(new[] { "p1", "p2" }));
        Assert.That(commits[1].Sha, Is.EqualTo("f2"));
        Assert.That(commits[1].Refs, Is.Empty);
        Assert.That(commits[1].Parents, Is.Empty);
    }

    /// <summary>What stands for a hidden file's content is true of a secret and of a name that can't be read.</summary>
    [TestCase("diff --git a/.env b/.env")]
    [TestCase("diff --git a/one.txt b/two.txt")]
    public void Scrub_SaysWhyAFileIsHidden(string first) =>
        Assert.That(GitOutputParser.Scrub($"{first}\n+SECRET=1\n"),
            Is.EqualTo($"{first}\nBinary files differ (not shown: a secret file, or a name that can't be read)\n"));

    /// <summary>A secret file stays listed in the diff, but none of its content does.</summary>
    [Test]
    public void Scrub_KeepsASecretFilesLine_ButNotItsContent()
    {
        string diff =
            GitOutputParser.Scrub("diff --git a/src/a.cs b/src/a.cs\n+code\ndiff --git a/.env b/.env\n+SECRET=1\n");

        Assert.That(diff, Does.Contain("+code"));
        Assert.That(diff,
            Does.Contain($"diff --git a/.env b/.env\n{MessageText.Format(ApiGitText.SecretDiffBinary)}"));
        Assert.That(diff, Does.Not.Contain("SECRET"));
    }

    /// <summary>
    /// A patch with no secret file comes back as it was, a line of content that looks like a file's start included.
    /// </summary>
    [Test]
    public void Scrub_APatchWithNoSecret_ComesBackWhole()
    {
        const string patch = "diff --git a/a.cs b/a.cs\n+diff --git a/.env b/.env\ndiff --git a/b.cs b/b.cs\n-old\n";

        Assert.That(GitOutputParser.Scrub(patch), Is.EqualTo(patch));
    }

    /// <summary>A sha is seven to forty hex digits, either case.</summary>
    [TestCase("abc1234", true)]
    [TestCase("ABCDEF0", true)]
    [TestCase("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", true)]
    [TestCase("abc123", false)]
    [TestCase("abc123g", false)]
    [TestCase("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", false)]
    public void CommitHash_IsSevenToFortyHexDigits(string text, bool expected) =>
        Assert.That(GitOutputParser.CommitHash().IsMatch(text), Is.EqualTo(expected));
}
