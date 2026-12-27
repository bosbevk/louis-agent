using LouisAgent.Abstractions.Tools.Git;

namespace LouisAgent.Core.IntegrationTests.Abstractions.Git;

/// <summary>
/// Windows gives a file a short name beside its own, and a setting that names a secret file by it is refused as well.
/// Skipped where the drive makes no short names.
/// </summary>
[Platform(Include = "Win", Reason = "Only Windows gives a file a short name.")]
[Category("Integration")]
public class GitSettingShortNameTests
{
    private string _repository = null!;

    /// <summary>A folder with a <c>.git</c> in it.</summary>
    [SetUp]
    public void SetUp()
    {
        _repository = Directory.CreateTempSubdirectory("git-setting-short-names-").FullName;
        Directory.CreateDirectory(Path.Combine(_repository, ".git"));
    }

    /// <summary>Removes the folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_repository, recursive: true);

    /// <summary>The short name is refused alone and as a whole path.</summary>
    [TestCase(".env", "ENV~1")]
    [TestCase("credentials.json", "CREDEN~1.JSO")]
    public void ASecretsShortName_IsRefused(string name, string shortName)
    {
        File.WriteAllText(Path.Combine(_repository, name), "KEY=made-up\n");
        string shortPath = Path.Combine(_repository, shortName);
        Outside.Tool(File.Exists(shortPath), "This drive makes no short names");

        Assert.That(RefusalOf(shortName) ?? "", Does.Contain("core.attributesfile"));
        Assert.That(RefusalOf(shortPath) ?? "", Does.Contain("core.attributesfile"));
    }

    /// <summary>An ordinary file's short name refuses nothing.</summary>
    [Test]
    public void AnOrdinaryFilesShortName_RefusesNothing()
    {
        File.WriteAllText(Path.Combine(_repository, "attributes.txt"), "*.txt text\n");
        Outside.Tool(File.Exists(Path.Combine(_repository, "ATTRIB~1.TXT")), "This drive makes no short names");

        Assert.That(RefusalOf("ATTRIB~1.TXT"), Is.Null);
    }

    /// <summary>Why git may not run in the repository when its attributes file is this one.</summary>
    private string? RefusalOf(string attributesFile)
    {
        Assert.That(GitSettings.TryRead(0, $"core.attributesfile\n{attributesFile}\0", out var settings), Is.True);
        return settings.RefusalFor(_repository);
    }
}
