namespace LouisAgent.Packs.Git.IntegrationTests.Secrets;

/// <summary>
/// Whatever header git writes for a secret file, a diff lists the file and shows none of it, while an ordinary file
/// in the same diff still shows. On real git, in a repository of made-up values.
/// </summary>
[Category("Integration")]
public class SecretPatchTests
{
    private SecretRepository _repo = null!;

    /// <summary>A fresh repository, its ordinary file changed so that every diff has something to show.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new SecretRepository();
        _repo.Write("readme.md", "Hello\nWorld\n");
    }

    /// <summary>Removes the repository.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>A changed secret is hidden, in a folder git quotes the name of too.</summary>
    [TestCase("config/.env", "config/.env")]
    [TestCase("ü/.env", "\\303\\274/.env")]
    [TestCase("credentials.json", "credentials.json")]
    public void AChangedSecret_IsListed_AndHidden(string file, string listedAs)
    {
        _repo.Write(file, SecretRepository.Settings("second"));

        AssertHidden(_repo.Changes.DiffUnstaged(), listedAs);
    }

    /// <summary>A new secret, a deleted one and an empty one are hidden.</summary>
    [Test]
    public void ANewSecret_AndADeletedOne_AreHidden()
    {
        _repo.Write("a b/new b/.env.local", SecretRepository.Settings("new"));
        _repo.Write("empty.key", "");
        _repo.Delete("credentials.json");
        _repo.Git("add", "-A");

        string diff = _repo.Changes.DiffStaged();

        AssertHidden(diff, "a b/new b/.env.local");
        AssertHidden(diff, "empty.key");
        AssertHidden(diff, "credentials.json");
    }

    /// <summary>
    /// A secret renamed to a plain name, or a plain file renamed to a secret's, is hidden either way.
    /// </summary>
    [TestCase("config/.env", "plain.txt")]
    [TestCase("config/.env", "with space.txt")]
    [TestCase("ü/.env", "plain.txt")]
    [TestCase("plain.txt", "config/.env.new")]
    public void ARename_IsHidden_WhicheverNameIsTheSecret(string from, string to)
    {
        // The plain file with a secret's lines is committed first, so that git sees its rename.
        _repo.Write("readme.md", "Hello\n");
        _repo.Write("plain.txt", SecretRepository.Settings("first"));
        _repo.Commit("Plain");
        if (from != "plain.txt") _repo.Git("rm", "-q", "plain.txt");
        _repo.Commit("Ready");

        _repo.Git("mv", from, to);
        _repo.Write(to, SecretRepository.Settings("moved"));
        _repo.Write("readme.md", "Hello\nWorld\n");
        _repo.Git("add", "-A");

        AssertHidden(_repo.Changes.DiffStaged(), $"b/{to}");
    }

    /// <summary>A plain file copied from a secret is hidden, where git's settings ask for copies.</summary>
    [Test]
    public void ACopyOfASecret_IsHidden()
    {
        _repo.Git("config", "diff.renames", "copies");
        _repo.Write("copy.txt", SecretRepository.Settings("copied"));
        _repo.Write("config/.env", SecretRepository.Settings("second"));
        _repo.Git("add", "-A");

        AssertHidden(_repo.Changes.DiffStaged(), "b/copy.txt");
    }

    /// <summary>A secret two branches changed is hidden while its conflict stands.</summary>
    [TestCase("config/.env", "diff --cc config/.env")]
    [TestCase("ü/.env", "diff --cc \"\\303\\274/.env\"")]
    public void AConflictedSecret_IsListed_AndHidden(string file, string listedAs)
    {
        _repo.Commit("Readme");
        _repo.Git("switch", "-q", "-c", "other");
        _repo.Write(file, SecretRepository.Settings("theirs"));
        _repo.Commit("Theirs");
        _repo.Git("switch", "-q", "main");
        _repo.Write(file, SecretRepository.Settings("ours"));
        _repo.Commit("Ours");
        _repo.Git("merge", "other");
        _repo.Write("readme.md", "Hello\nWorld\nWorld\n");

        AssertHidden(_repo.Changes.DiffUnstaged(), listedAs);
    }

    /// <summary>The repository's own settings change how git writes a header, never what is hidden.</summary>
    [TestCase("diff.noprefix", "true")]
    [TestCase("diff.mnemonicPrefix", "true")]
    [TestCase("diff.srcPrefix", "from/the/")]
    [TestCase("diff.srcPrefix", "from", "diff.dstPrefix", "from")]
    [TestCase("color.ui", "always")]
    [TestCase("color.diff", "always")]
    public void ASettingOfGits_ShowsNoSecret(params string[] settings)
    {
        foreach (string[] setting in settings.Chunk(2)) _repo.Git("config", setting[0], setting[1]);
        _repo.Write("config/.env", SecretRepository.Settings("second"));
        _repo.Write("credentials.json", SecretRepository.Settings("second"));

        string diff = _repo.Changes.DiffUnstaged();

        // The header reads as git documents it, whatever the settings say.
        AssertHidden(diff, "diff --git a/config/.env b/config/.env");
        AssertHidden(diff, "diff --git a/credentials.json b/credentials.json");
    }

    /// <summary>A folder's name that reads as the header's middle does neither hide nor show the wrong file.</summary>
    [TestCase("x b/credentials.json", true)]
    [TestCase("x b/.env b/plain.txt", false)]
    [TestCase("how to use .env files.txt", false)]
    public void APathThatLooksLikeTwo_IsReadAsOne(string file, bool secret)
    {
        _repo.Write(file, SecretRepository.Settings("first"));
        _repo.Git("add", "-A");

        string diff = _repo.Changes.DiffStaged();

        Assert.That(diff, Does.Contain($"diff --git a/{file} b/{file}").And.Contain("+World"));
        Assert.That(diff.Contains(SecretRepository.Value), Is.EqualTo(!secret));
    }

    /// <summary>A secret stays hidden whole, whatever its lines look like and end in.</summary>
    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\r")]
    public void ALineOfASecretThatLooksLikeAHeader_EndsNothing(string lineBreak)
    {
        string[] lines = ["A=1", "diff --git a/plain.txt b/plain.txt", "--- a/plain.txt", "KEY=made-up", ""];
        _repo.Write("config/.env", string.Join(lineBreak, lines));

        AssertHidden(_repo.Changes.DiffUnstaged(), "config/.env");
    }

    /// <summary>The diff names the file, shows none of a secret's value, and still shows the ordinary change.</summary>
    private static void AssertHidden(string diff, string listedAs)
    {
        Assert.Multiple(() =>
        {
            Assert.That(diff, Does.Contain(listedAs), "the secret file is no longer listed");
            Assert.That(diff, Does.Not.Contain(SecretRepository.Value), "a secret's value shows");
            Assert.That(diff, Does.Contain("+World"), "the ordinary change is gone");
        });
    }
}
