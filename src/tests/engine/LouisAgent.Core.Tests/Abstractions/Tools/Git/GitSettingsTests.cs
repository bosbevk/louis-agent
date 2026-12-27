using LouisAgent.Abstractions.Tools.Git;

namespace LouisAgent.Core.Tests.Abstractions.Tools.Git;

/// <summary>
/// What git listed of its settings: every program it names is passed empty, and one that names a secret file, however
/// it is written, refuses the run and says which it is. A setting that names an ordinary file changes nothing.
/// </summary>
public class GitSettingsTests
{
    /// <summary>A folder with no repository in it or above it, so that only the names count.</summary>
    private static readonly string Folder = Path.GetTempPath();

    /// <summary>A setting that names a secret file refuses the run, and the refusal names the setting.</summary>
    [TestCase("blame.ignorerevsfile", ".env")]
    [TestCase("core.attributesfile", "config/credentials.json")]
    [TestCase("core.attributesfile", ":(optional)id_rsa")]
    [TestCase("core.attributesfile", "credentials.json::$DATA")]
    [TestCase("mailmap.file", "~/.secrets")]
    [TestCase("mailmap.file", "SECRETS.yaml")]
    [TestCase("mailmap.blob", "HEAD:config/.env")]
    [TestCase("mailmap.blob", "HEAD:id_rsa")]
    [TestCase("mailmap.blob", "84816bd")]
    [TestCase("include.path", "../config/.env")]
    [TestCase("includeif.gitdir:/a b/.path", "/work/signing.key")]
    public void ASettingThatNamesASecret_RefusesTheRun(string key, string value) =>
        Assert.That(Read($"{key}\n{value}\0").RefusalFor(Folder),
            Does.StartWith($"Not run: git's setting {key} names a secret file"));

    /// <summary>The secret one is found among the ordinary ones, wherever it stands.</summary>
    [Test]
    public void ASecretAmongOthers_IsFound()
    {
        var settings = Read("include.path\n~/.gitconfig-work\0filter.lfs.clean\ngit-lfs clean\0mailmap.file\n.env\0");

        Assert.That(settings.RefusalFor(Folder), Does.Contain("mailmap.file"));
    }

    /// <summary>The settings people really have refuse nothing.</summary>
    [TestCase("blame.ignorerevsfile\n.git-blame-ignore-revs\0")]
    [TestCase("core.attributesfile\n~/.gitattributes\0")]
    [TestCase("mailmap.file\nC:/Users/me/.mailmap\0")]
    [TestCase("mailmap.blob\nHEAD:.mailmap\0")]
    [TestCase("mailmap.blob\n\0")]
    [TestCase("include.path\n~/.config/git/work.inc\0includeif.gitdir:~/work/.path\n~/.gitconfig-work\0")]
    [TestCase("filter.lfs.clean\ngit-lfs clean -- .env\0")]
    [TestCase("")]
    public void AnOrdinarySetting_RefusesNothing(string listed) =>
        Assert.That(Read(listed).RefusalFor(Folder), Is.Null);

    /// <summary>
    /// Every program is passed empty by its whole key, one that holds an <c>=</c> or a space too, and no file is.
    /// </summary>
    [Test]
    public void EveryProgram_IsPassedEmpty_AndNoFile()
    {
        var settings = Read(
            "filter.a=b.clean\nsh -c 'one\ntwo'\0diff.my driver.command\n\0include.path\nwork.inc\0diff.x.textconv\0");

        string[] blanked =
        [
            "--config-env=filter.a=b.clean=GIT_READ_EMPTY",
            "--config-env=diff.my driver.command=GIT_READ_EMPTY",
            "--config-env=diff.x.textconv=GIT_READ_EMPTY",
        ];
        Assert.That(settings.BlankedPrograms, Is.EqualTo(blanked));
    }

    /// <summary>A list read line by line, with Windows line ends, holds the same settings.</summary>
    [Test]
    public void AListReadByLines_HoldsTheSame()
    {
        var settings = Read("filter.a.clean\r\ncat\0mailmap.file\r\n.env\0\r\n");

        Assert.That(settings.BlankedPrograms, Is.EqualTo(new[] { "--config-env=filter.a.clean=GIT_READ_EMPTY" }));
        Assert.That(settings.RefusalFor(Folder), Does.Contain("mailmap.file"));
    }

    /// <summary>
    /// Git said there is no such setting only when it ended with 1 and listed none; all else is no list.
    /// </summary>
    [TestCase(0, "", true)]
    [TestCase(0, "mailmap.file\nx\0", true)]
    [TestCase(1, "", true)]
    [TestCase(1, "\r\n", true)]
    [TestCase(1, "fatal: something else", false)]
    [TestCase(128, "", false)]
    [TestCase(-1, "", false)]
    public void AList_IsReadOnlyWhenGitGaveOne(int exitCode, string listed, bool read) =>
        Assert.That(GitSettings.TryRead(exitCode, listed, out _), Is.EqualTo(read));

    /// <summary>The settings in a list git gave.</summary>
    private static GitSettings Read(string listed)
    {
        Assert.That(GitSettings.TryRead(0, listed, out var settings), Is.True);
        return settings;
    }
}
