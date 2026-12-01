using LouisAgent.Core.Config;

namespace LouisAgent.Core.Tests.Config;

/// <summary>Setting one line of an env file changes that line and nothing else.</summary>
public class EnvFileTests
{
    private const string Comment = "The PC's culture.";

    /// <summary>Sets the host's culture in the text given.</summary>
    private static string Set(string content, string value = "en-ZA") =>
        EnvFile.SetValue(content, "HOST_CULTURE", value, Comment, out _);

    /// <summary>A line already there is replaced, and every other line kept.</summary>
    [Test]
    public void ExistingLine_IsReplaced_EverythingElseKept()
    {
        const string env = "# LLM\nLLM_PROFILE=ollama\nHOST_CULTURE=en-GB\nAGENT_FUNCTION=louis\n";

        string updated = EnvFile.SetValue(env, "HOST_CULTURE", "en-ZA", Comment, out bool replaced);

        Assert.That(replaced, Is.True);
        Assert.That(updated, Is.EqualTo("# LLM\nLLM_PROFILE=ollama\nHOST_CULTURE=en-ZA\nAGENT_FUNCTION=louis\n"));
    }

    /// <summary>A setting not there yet is added at the end, under its comment.</summary>
    [Test]
    public void Missing_IsAppendedWithItsComment()
    {
        string updated = EnvFile.SetValue("LLM_PROFILE=ollama\n", "HOST_CULTURE", "en-ZA", Comment, out bool replaced);

        Assert.That(replaced, Is.False);
        Assert.That(updated, Is.EqualTo("LLM_PROFILE=ollama\n\n# The PC's culture.\nHOST_CULTURE=en-ZA\n"));
    }

    /// <summary>A file with no final newline still gets the setting on a line of its own.</summary>
    [Test]
    public void NoFinalNewline_StillAppendsOnItsOwnLine()
    {
        Assert.That(Set("LLM_PROFILE=ollama"),
            Is.EqualTo("LLM_PROFILE=ollama\n\n# The PC's culture.\nHOST_CULTURE=en-ZA\n"));
    }

    /// <summary>A Windows checkout's CRLF endings are kept, and the new lines match them.</summary>
    [Test]
    public void CrlfFile_KeepsCrlf()
    {
        Assert.That(Set("LLM_PROFILE=ollama\r\nHOST_CULTURE=en-GB\r\nX=1\r\n"),
            Is.EqualTo("LLM_PROFILE=ollama\r\nHOST_CULTURE=en-ZA\r\nX=1\r\n"));
        Assert.That(Set("LLM_PROFILE=ollama\r\n"),
            Is.EqualTo("LLM_PROFILE=ollama\r\n\r\n# The PC's culture.\r\nHOST_CULTURE=en-ZA\r\n"));
    }

    /// <summary>A commented-out example is documentation, not the setting, so it stays.</summary>
    [Test]
    public void CommentedExample_IsLeftAlone()
    {
        string updated = Set("# HOST_CULTURE=en-US\nLLM_PROFILE=ollama\n");

        Assert.That(updated, Does.StartWith("# HOST_CULTURE=en-US\nLLM_PROFILE=ollama\n"));
        Assert.That(updated, Does.EndWith("\nHOST_CULTURE=en-ZA\n"));
    }

    /// <summary>A comment that repeats the line is not the one that changes.</summary>
    [Test]
    public void ACommentRepeatingTheLine_IsNotTheOneChanged()
    {
        Assert.That(Set("# HOST_CULTURE=en-GB\nHOST_CULTURE=en-GB\n"),
            Is.EqualTo("# HOST_CULTURE=en-GB\nHOST_CULTURE=en-ZA\n"));
    }

    /// <summary>A setting whose name only starts the same is another setting.</summary>
    [Test]
    public void ASettingThatOnlyStartsTheSame_IsNotReplaced()
    {
        string updated = Set("HOST_CULTURE_OLD=x\n");

        Assert.That(updated, Does.StartWith("HOST_CULTURE_OLD=x\n").And.EndWith("\nHOST_CULTURE=en-ZA\n"));
    }

    /// <summary>An empty file gets the setting with its comment.</summary>
    [Test]
    public void EmptyFile_GetsTheSetting()
    {
        Assert.That(Set(""), Is.EqualTo("\n# The PC's culture.\nHOST_CULTURE=en-ZA\n"));
    }

    /// <summary>A name with a space, or a value over two lines, is refused before anything is written.</summary>
    [Test]
    public void BadKeyOrMultiLineValue_Throw()
    {
        Assert.That(() => EnvFile.SetValue("", "host culture", "x", Comment, out _), Throws.ArgumentException);
        Assert.That(() => EnvFile.SetValue("", "HOST_CULTURE", "en-ZA\nEVIL=1", Comment, out _),
            Throws.ArgumentException);
    }

    /// <summary>A section's key, as the probe writes the host's culture, is a setting name like any other.</summary>
    [Test]
    public void ASectionsKey_IsASettingName()
    {
        string updated = EnvFile.SetValue("Agent__HostCulture=en-GB\n", "Agent__HostCulture", "en-ZA", Comment,
            out bool replaced);

        Assert.That(replaced, Is.True);
        Assert.That(updated, Is.EqualTo("Agent__HostCulture=en-ZA\n"));
    }

    /// <summary>Writing to a file on disk adds the setting, then replaces it.</summary>
    [Test]
    public void Write_UpdatesTheFileOnDisk()
    {
        string dir = Directory.CreateTempSubdirectory("env-file-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "config"));
            string env = Path.Combine(dir, "config", ".env");
            File.WriteAllText(env, "LLM_PROFILE=ollama\n");

            Assert.That(EnvFile.Find(Path.Combine(dir, "config")), Is.EqualTo(env));
            Assert.That(EnvFile.Write(env, "HOST_CULTURE", "en-ZA", Comment), Is.False);
            Assert.That(EnvFile.Write(env, "HOST_CULTURE", "en-GB", Comment), Is.True);
            Assert.That(File.ReadAllText(env), Does.EndWith("\nHOST_CULTURE=en-GB\n").And.Not.Contain("en-ZA"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>
    /// A host told where its config is goes there, whatever folder it runs from: a framework can't assume your
    /// folders.
    /// </summary>
    [Test]
    public void TheConfigDirectorySetting_WinsOverTheSearch()
    {
        string dir = Directory.CreateTempSubdirectory("env-file-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "config"));
            File.WriteAllText(Path.Combine(dir, "config", ".env"), "A=1\n");
            string told = Directory.CreateDirectory(Path.Combine(dir, "demo", "settings")).FullName;

            Assert.That(EnvFile.FindConfigDirectory(dir, name => name == "CONFIG_DIRECTORY" ? told : null),
                Is.EqualTo(told));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>With nothing set it searches upward, so a demo run from its folder finds its own.</summary>
    [Test]
    public void NoConfigDirectorySetting_SearchesUpward()
    {
        string dir = Directory.CreateTempSubdirectory("env-file-").FullName;
        try
        {
            string config = Directory.CreateDirectory(Path.Combine(dir, "config")).FullName;
            File.WriteAllText(Path.Combine(config, ".env"), "A=1\n");
            string below = Directory.CreateDirectory(Path.Combine(dir, "hosts", "api")).FullName;

            Assert.That(EnvFile.FindConfigDirectory(below, _ => null), Is.EqualTo(config));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
