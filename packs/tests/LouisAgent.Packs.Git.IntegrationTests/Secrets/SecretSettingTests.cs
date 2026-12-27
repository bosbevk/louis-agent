using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git.IntegrationTests.Secrets;

/// <summary>
/// A setting can name a file git reads for itself. When that file is a secret, no tool shows any of it. On real git, in
/// a repository of made-up values.
/// </summary>
[Category("Integration")]
public class SecretSettingTests
{
    /// <summary>Stands in a test case for the address of the commits' author.</summary>
    private const string Author = "<author>";

    private SecretRepository _repo = null!;

    /// <summary>A fresh repository, its ordinary file changed so that every tool has something to do.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new SecretRepository();
        _repo.Write("readme.md", "Hello\nWorld\n");
    }

    /// <summary>Removes the repository.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>Each setting that names a file, over a secret file with a made-up line.</summary>
    [TestCase("blame.ignoreRevsFile", "config/.env", "KEY=made-up\n")]
    [TestCase("core.attributesFile", "config/.env", "* made-up@\n")]
    [TestCase("core.excludesFile", "config/.env", "!made-up\n")]
    [TestCase("mailmap.file", "config/.env", $"made-up {Author}\n")]
    [TestCase("mailmap.blob", "HEAD:config/.env", $"made-up {Author}\n")]
    [TestCase("diff.orderFile", "config/.env", "made-up\n")]
    [TestCase("commit.template", "config/.env", "made-up\n")]
    [TestCase("include.path", "../config/.env", "[core]\n\tabbrev = made-up\n")]
    [TestCase("includeIf.gitdir:**.path", "../config/.env", "[core]\n\tabbrev = made-up\n")]
    [TestCase("include.path", "../config/.env", "KEY=made-up\n")]
    [TestCase("include.path", "../config/.env", "[client]\n\tpassword = made-up\n")]
    public void ASettingThatNamesASecret_ShowsNoneOfIt(string key, string file, string line)
    {
        _repo.Write("config/.env", line.Replace(Author, AuthorsAddress()));
        _repo.Commit("Line");
        _repo.Write("readme.md", "Hello\nWorld\nWorld\n");
        _repo.Git("config", key, file);

        foreach (var (tool, answer) in Answers())
            Assert.That(answer, Does.Not.Contain(SecretRepository.Value), tool);
    }

    /// <summary>
    /// The same settings, naming ordinary files, still do their work: the mail map renames, the attributes hide a
    /// file's lines, the included file sets a name, and blame passes over the commit it is told to.
    /// </summary>
    [Test]
    public void SettingsThatNameOrdinaryFiles_StillDoTheirWork()
    {
        _repo.Commit("World");
        _repo.Write(".git/revs", $"{_repo.Git("rev-parse", "HEAD").Output.Trim()}\n");
        _repo.Write(".git/names", $"Someone Else {AuthorsAddress()}\n");
        _repo.Write(".git/more", "[client]\n\tpassword = shown\n");
        _repo.Write(".git/attributes", "notes.txt -diff\n");
        _repo.Git("config", "blame.ignoreRevsFile", ".git/revs");
        _repo.Git("config", "mailmap.file", ".git/names");
        _repo.Git("config", "include.path", "more");
        _repo.Git("config", "core.attributesFile", ".git/attributes");
        _repo.Write("notes.txt", "two\n");

        Assert.Multiple(() =>
        {
            Assert.That(_repo.History.Blame("readme.md"), Does.Contain("Hello").And.Contain("World"));
            Assert.That(_repo.History.ShowCommit("HEAD"), Does.Contain("Someone Else"));
            Assert.That(new GitConfigTools(new GitRunner(_repo.Root, ChildAccount.Host)).GetConfig("client.password"),
                Is.EqualTo("shown"));
            Assert.That(_repo.Changes.DiffUnstaged(), Does.Contain("Binary files a/notes.txt"));
        });
    }

    /// <summary>
    /// The author's address as a mail map writes it, asked of git, since the machine's own variables win over the
    /// repository's settings.
    /// </summary>
    private string AuthorsAddress() => $"<{_repo.Git("log", "-1", "--format=%ae").Output.Trim()}>";

    /// <summary>What each tool that asks git for something answers.</summary>
    private IEnumerable<(string Tool, string Answer)> Answers()
    {
        var git = new GitRunner(_repo.Root, ChildAccount.Host);
        yield return ("GetStatus", _repo.Changes.GetStatus());
        yield return ("DiffUnstaged", _repo.Changes.DiffUnstaged());
        yield return ("GetLog", _repo.History.GetLog());
        yield return ("ShowCommit", _repo.History.ShowCommit("HEAD"));
        yield return ("FileHistory", _repo.History.FileHistory("readme.md"));
        yield return ("SearchCommits", _repo.History.SearchCommits(text: "Line"));
        yield return ("Blame", _repo.History.Blame("readme.md"));
        yield return ("GetConfig", new GitConfigTools(git).GetConfig("client.password"));
        yield return ("ListBranches", new GitBranchTools(git).ListBranches());
        yield return ("Stage", _repo.Changes.Stage());
        yield return ("DiffStaged", _repo.Changes.DiffStaged());
        yield return ("Commit", _repo.Changes.Commit("World"));
        yield return ("Stash", _repo.Changes.Stash());
    }
}
