using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git.IntegrationTests.Secrets;

/// <summary>
/// A diff that fails, or is longer than an answer may be, still shows no secret file's content and still says so; an
/// ordinary one reads as git wrote it. On real git, in a repository of made-up values.
/// </summary>
[Category("Integration")]
public class PatchAnswerTests
{
    /// <summary>How long an answer may be before it is cut.</summary>
    private const int Limit = 12_000;

    private SecretRepository _repo = null!;

    /// <summary>A fresh repository.</summary>
    [SetUp]
    public void SetUp() => _repo = new SecretRepository();

    /// <summary>Removes the repository.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>
    /// A diff git gives up on half way says its exit code and git's reason, and hides the secret it came past first.
    /// </summary>
    [Test]
    public void ADiffThatFails_SaysWhy_AndHidesTheSecret()
    {
        // The content the second file is compared with is gone, so git writes the first file's part and stops.
        string blob = _repo.Git("rev-parse", "HEAD:notes.txt").Output.Trim();
        _repo.Write("config/.env", SecretRepository.Settings("second"));
        _repo.Write("notes.txt", "two\n");
        _repo.Git("add", "-A");
        _repo.Delete($".git/objects/{blob[..2]}/{blob[2..]}");

        string diff = _repo.Changes.DiffStaged();

        Assert.Multiple(() =>
        {
            Assert.That(diff, Does.StartWith("[Exit Code 128]").And.Contain("fatal:"));
            Assert.That(diff, Does.Contain("diff --git a/config/.env b/config/.env"));
            Assert.That(diff, Does.Not.Contain(SecretRepository.Value));
        });
    }

    /// <summary>
    /// A long secret takes no room in the answer: the ordinary file after it still shows, whole and with no cut.
    /// </summary>
    [Test]
    public void ALongSecret_LeavesTheFilesAfterItInTheAnswer()
    {
        _repo.Write("config/.env", string.Concat(Enumerable.Repeat(SecretRepository.Settings("long"), 100)));
        _repo.Write("readme.md", "Hello\nWorld\n");

        string diff = _repo.Changes.DiffUnstaged();

        Assert.That(diff, Does.Contain("+World").And.Not.Contain("truncated"));
        Assert.That(diff, Does.Not.Contain(SecretRepository.Value));
    }

    /// <summary>A diff cut at the limit says so, wherever in a secret's part or its header the limit falls.</summary>
    [Test]
    public void ADiffOverTheLimit_SaysItWasCut_WhereverTheLimitFalls([Range(0, 200, 20)] int before)
    {
        // An ordinary file first, nearly as long as an answer, then the secret, then an ordinary file as long again.
        _repo.Write("a.txt", $"{new string('x', Limit - 300 + before)}\n");
        _repo.Write("z.txt", $"{new string('z', Limit)}\n");
        _repo.Write("config/.env", SecretRepository.Settings("second"));
        _repo.Git("add", "-A");

        string diff = _repo.Changes.DiffStaged();

        Assert.That(diff, Does.Match(@"\.\.\. \[truncated \d+ chars\]$").And.Not.Contain(SecretRepository.Value));
        Assert.That(diff, Has.Length.LessThan(Limit + 100));
    }

    /// <summary>A diff with no secret in it is the answer any other read of git's gives, letter for letter.</summary>
    [TestCase("Hello\nWorld\n")]
    [TestCase("Hello\r\nWorld\r\n")]
    [TestCase("Hello\rWorld")]
    [TestCase("Môre sê die reënboë\n")]
    public void AnOrdinaryDiff_ReadsAsAnyReadOfGits(string content)
    {
        _repo.Write("readme.md", content);
        _repo.Write("notes.txt", string.Concat(Enumerable.Repeat("a line of notes\n", 2000)));
        var git = new GitRunner(_repo.Root, ChildAccount.Host);

        string diff = _repo.Changes.DiffUnstaged("readme.md");

        Assert.That(diff, Is.EqualTo(git.Read(["diff", .. GitReads.DiffOptions, "--", "readme.md"])));
        Assert.That(_repo.Changes.DiffUnstaged(), Is.EqualTo(git.Read(["diff", .. GitReads.DiffOptions])));
    }

    /// <summary>What git warns of beside a diff is still in the answer, and a diff of nothing still says so.</summary>
    [Test]
    public void AWarning_AndADiffOfNothing_AreStillSaid()
    {
        string nothing = _repo.Changes.DiffUnstaged();
        _repo.Git("config", "core.autocrlf", "true");
        _repo.Write("readme.md", "Hello\nWorld\n");

        Assert.That(nothing, Does.Contain("no output"));
        Assert.That(_repo.Changes.DiffUnstaged(), Does.Contain("warning:").And.Contain("+World"));
    }
}
