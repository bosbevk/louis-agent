using LouisAgent.Abstractions.Tools.Git;

namespace LouisAgent.Core.IntegrationTests.Abstractions.Git;

/// <summary>
/// A setting that names an ordinary file, which is a link to a secret one, is refused as the secret itself is. Skipped
/// where this machine can't make a link to a file.
/// </summary>
[Category("Integration")]
public class GitSettingLinkTests
{
    private string _repository = null!;

    /// <summary>A folder with a <c>.git</c> in it, a secret file and an ordinary one.</summary>
    [SetUp]
    public void SetUp()
    {
        _repository = Directory.CreateTempSubdirectory("git-setting-links-").FullName;
        Directory.CreateDirectory(Path.Combine(_repository, ".git", "info"));
        Directory.CreateDirectory(Path.Combine(_repository, "src"));
        File.WriteAllText(Path.Combine(_repository, ".env"), "KEY=made-up\n");
        File.WriteAllText(Path.Combine(_repository, "revs.txt"), "\n");
    }

    /// <summary>Removes the folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_repository, recursive: true);

    /// <summary>
    /// The link is followed from the repository's top, though git runs in a folder of it, and from its <c>.git</c>,
    /// where an included file's path starts; a link to a link is followed too.
    /// </summary>
    [TestCase("blame.ignorerevsfile", "first", "")]
    [TestCase("blame.ignorerevsfile", "first", "src")]
    [TestCase("blame.ignorerevsfile", "second", "")]
    [TestCase("include.path", "../first", "src")]
    public void ALinkToASecret_IsRefused(string key, string value, string folder)
    {
        Link("first", ".env");
        Link("second", "first");

        Assert.That(RefusalOf(key, value, folder), Does.Contain(key));
    }

    /// <summary>A file git reads with no setting at all is checked too, and the refusal names it.</summary>
    [TestCase(".git-blame-ignore-revs", ".env")]
    [TestCase(".git/info/attributes", "../../.env")]
    public void AFileGitReadsByDefault_ThatIsALinkToASecret_IsRefused(string file, string target)
    {
        Link(file, target);

        Assert.That(RefusalWithNoSettings("src") ?? "", Does.Contain(file));
    }

    /// <summary>A link to an ordinary file refuses nothing, by a setting or by default.</summary>
    [Test]
    public void ALinkToAnOrdinaryFile_RefusesNothing()
    {
        Link("first", "revs.txt");
        Link(".git-blame-ignore-revs", "revs.txt");

        Assert.That(RefusalOf("blame.ignorerevsfile", "first", ""), Is.Null);
        Assert.That(RefusalWithNoSettings(""), Is.Null);
    }

    /// <summary>Links that lead in a circle have no end to check, so they are refused.</summary>
    [Test]
    public void ACircleOfLinks_IsRefused()
    {
        Link("first", "second");
        Link("second", "first");

        Assert.That(RefusalOf("blame.ignorerevsfile", "first", ""), Is.Not.Null);
    }

    /// <summary>Why git may not run in this folder of the repository with this setting.</summary>
    private string? RefusalOf(string key, string value, string folder)
    {
        Assert.That(GitSettings.TryRead(0, $"{key}\n{value}\0", out var settings), Is.True);
        return settings.RefusalFor(Path.Combine(_repository, folder));
    }

    /// <summary>Why git may not run in this folder of the repository when its configuration sets nothing.</summary>
    private string? RefusalWithNoSettings(string folder)
    {
        Assert.That(GitSettings.TryRead(1, "", out var settings), Is.True);
        return settings.RefusalFor(Path.Combine(_repository, folder));
    }

    /// <summary>Makes a link in the repository, or skips the test where this machine can't.</summary>
    private void Link(string name, string target)
    {
        bool made;
        try
        {
            File.CreateSymbolicLink(Path.Combine(_repository, name), target);
            made = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            made = false;
        }

        Outside.Tool(made, "This machine can't make a symbolic link (Windows needs Developer Mode for one)");
    }
}
