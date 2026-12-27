namespace LouisAgent.Packs.Git.IntegrationTests.Secrets;

/// <summary>
/// The git tools that read history show a commit and its files' names, and no secret file's content, however the
/// model names what it wants. On real git, in a repository of made-up values.
/// </summary>
[Category("Integration")]
public class SecretReadTests
{
    private SecretRepository _repo = null!;

    /// <summary>A fresh repository.</summary>
    [SetUp]
    public void SetUp() => _repo = new SecretRepository();

    /// <summary>Removes the repository.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>A reference to anything but a commit shows no content.</summary>
    [TestCase("HEAD:config/.env")]
    [TestCase(":config/.env")]
    [TestCase("HEAD:credentials.json")]
    [TestCase("kept")]
    public void ShowCommit_OfAFilesContent_ShowsNoneOfIt(string reference)
    {
        _repo.Git("tag", "kept", "HEAD:config/.env");

        Assert.That(_repo.History.ShowCommit(reference), Does.Not.Contain(SecretRepository.Value));
    }

    /// <summary>A hash that is no commit's shows no content.</summary>
    [Test]
    public void ShowCommit_OfAFilesHash_ShowsNoneOfIt()
    {
        string hash = _repo.Git("rev-parse", "HEAD:config/.env").Output.Trim();

        Assert.That(_repo.History.ShowCommit(hash), Does.Not.Contain(SecretRepository.Value));
    }

    /// <summary>A commit by any of its names is shown as before, its message and its files.</summary>
    [TestCase("HEAD")]
    [TestCase("main")]
    [TestCase("v1")]
    [TestCase("noted")]
    [TestCase("HEAD^{/Begin}")]
    public void ShowCommit_OfACommit_ShowsItsMessageAndFiles(string reference)
    {
        _repo.Git("tag", "v1");
        _repo.Git("tag", "-a", "-m", "Noted", "noted");

        Assert.That(_repo.History.ShowCommit(reference), Does.Contain("Begin").And.Contain("config/.env"));
    }

    /// <summary>A blame of a secret file shows none of it, however its path is written.</summary>
    [TestCase("config/.env")]
    [TestCase("config/.env/")]
    [TestCase("config/.env/.")]
    [TestCase("credentials.json/")]
    [TestCase("credentials.json/.")]
    [TestCase("credentials.json.")]
    [TestCase("credentials.json ")]
    [TestCase("credentials.json::$DATA")]
    [TestCase("CREDENTIALS.JSON")]
    [TestCase("./credentials.json")]
    [TestCase(":(top)credentials.json")]
    [TestCase("config/../credentials.json")]
    [TestCase("config\\..\\credentials.json")]
    public void Blame_OfASecret_ShowsNoneOfIt(string path) =>
        Assert.That(_repo.History.Blame(path), Does.Not.Contain(SecretRepository.Value));

    /// <summary>A diff asked for by a pattern shows no secret it takes in.</summary>
    [TestCase("*")]
    [TestCase("credentials.jso?")]
    [TestCase(":(top,glob)**/credential*")]
    [TestCase("credentials.json/")]
    public void ADiff_OfAPatternThatTakesInASecret_ShowsNoneOfIt(string pattern)
    {
        _repo.Write("credentials.json", SecretRepository.Settings("second"));

        Assert.That(_repo.Changes.DiffUnstaged(pattern), Does.Not.Contain(SecretRepository.Value));
    }
}
