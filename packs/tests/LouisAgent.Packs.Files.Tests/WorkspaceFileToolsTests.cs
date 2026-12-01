using LouisAgent.Composition.Measures;
using LouisAgent.Composition.Web.Fetching;
using LouisAgent.Packs.Files;

namespace LouisAgent.Packs.Files.Tests;

/// <summary>
/// The files toolset's content in and out: read, write, append, the workspace's boundary, the secret-file checks and
/// the read cap.
/// </summary>
public class WorkspaceFileToolsTests
{
    /// <summary>A file written at a workspace-relative path reads back the same.</summary>
    [Test]
    public void WriteAndReadFile_UsesWorkspaceRelativePath()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);
            string result = tools.WriteWorkspaceFile("src/Example.cs", "class Example { }");

            Assert.That(result, Does.Contain("src"));
            Assert.That(tools.ReadWorkspaceFile("src/Example.cs"), Is.EqualTo("class Example { }"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A path that climbs out of the workspace is refused, for a read and a write.</summary>
    [Test]
    public void ReadAndWriteFile_RejectsPathsOutsideWorkspace()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);

            // Test with forward slashes (cross-platform)
            Assert.Throws<ArgumentException>(() => tools.ReadWorkspaceFile("../outside.txt"));
            Assert.Throws<ArgumentException>(() => tools.WriteWorkspaceFile("../outside.txt", "content"));

            // Backslash is a separator only on Windows; on Linux "..\outside.txt" is a file name inside the workspace.
            if (OperatingSystem.IsWindows())
            {
                Assert.Throws<ArgumentException>(() => tools.ReadWorkspaceFile("..\\outside.txt"));
                Assert.Throws<ArgumentException>(() => tools.WriteWorkspaceFile("..\\outside.txt", "content"));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A settings template such as config/.env.example is read, so the agent can answer which settings there are, and
    /// the real .env beside it stays blocked.
    /// </summary>
    [Test]
    public void ReadFile_AllowsAnEnvTemplate()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "config"));
        File.WriteAllText(Path.Combine(root, "config", ".env.example"), "LLM_PROFILE=anthropic");
        File.WriteAllText(Path.Combine(root, "config", ".env"), "SECRET=value");

        try
        {
            var tools = new WorkspaceFileTools(root);

            Assert.That(tools.ReadWorkspaceFile("config/.env.example"), Does.Contain("LLM_PROFILE=anthropic"));
            Assert.That(tools.ReadWorkspaceFile("config/.env"), Does.Contain("not allowed"),
                "the real file stays blocked");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A secret file is neither read nor written, and stays as it was.</summary>
    [Test]
    public void ReadAndWriteFile_BlocksSensitiveFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ".env"), "SECRET=value");

        try
        {
            var tools = new WorkspaceFileTools(root);

            Assert.That(tools.ReadWorkspaceFile(".env"), Does.Contain("not allowed"));
            Assert.That(tools.WriteWorkspaceFile(".env", "replacement"), Does.Contain("not allowed"));
            Assert.That(File.ReadAllText(Path.Combine(root, ".env")), Is.EqualTo("SECRET=value"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A write makes the folders its path needs.</summary>
    [Test]
    public void WriteAndReadFile_CreatesIntermediateDirectories()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);
            string result = tools.WriteWorkspaceFile("deep/nested/path/File.cs", "content");

            Assert.That(result, Does.Contain("deep"));
            Assert.That(File.Exists(Path.Combine(root, "deep", "nested", "path", "File.cs")), Is.True);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A second write replaces the first.</summary>
    [Test]
    public void ReadAndWriteFile_OverwritesExistingFile()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);
            tools.WriteWorkspaceFile("file.txt", "original");
            tools.WriteWorkspaceFile("file.txt", "updated");

            Assert.That(tools.ReadWorkspaceFile("file.txt"), Is.EqualTo("updated"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A file that isn't there is said not to be found.</summary>
    [Test]
    public void ReadNonExistentFile_ReturnsError()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);
            string result = tools.ReadWorkspaceFile("nonexistent.txt");

            Assert.That(result, Does.Contain("error").Or.Contain("Error").Or.Contain("not found"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>An absolute path outside the workspace is refused.</summary>
    [Test]
    public void ReadAndWriteFile_RejectsAbsolutePathsOutsideWorkspace()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);
            string outsidePath = Path.Combine(Path.GetTempPath(), "outside.txt");

            Assert.Throws<ArgumentException>(() => tools.ReadWorkspaceFile(outsidePath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>An append adds to the end of what is there.</summary>
    [Test]
    public void AppendToFile_AppendsContent()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);
            tools.WriteWorkspaceFile("file.txt", "initial");
            tools.AppendToFile("file.txt", " appended");

            Assert.That(tools.ReadWorkspaceFile("file.txt"), Is.EqualTo("initial appended"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>An append to a file that isn't there makes it.</summary>
    [Test]
    public void AppendToFile_CreatesFileIfNotExists()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var tools = new WorkspaceFileTools(root);

            tools.AppendToFile("newfile.txt", "content");

            Assert.That(File.Exists(Path.Combine(root, "newfile.txt")), Is.True);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// The read cap is exactly a megabyte: just over a million bytes is read; more is refused, named.
    /// </summary>
    [Test]
    public void AFileOverTheReadCap_IsRefused_NamingIt()
    {
        string root = Path.Combine(Path.GetTempPath(), $"louis-agent-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "long.txt"), new string('x', 1_000_001));
        File.WriteAllText(Path.Combine(root, "huge.txt"), new string('x', (int)WorkspaceFileTools.LargestRead + 1));

        try
        {
            var tools = new WorkspaceFileTools(root);
            string cap = new ByteSize(WorkspaceFileTools.LargestRead).Text;

            Assert.Multiple(() =>
            {
                Assert.That(tools.ReadWorkspaceFile("long.txt"), Has.Length.EqualTo(1_000_001));
                Assert.That(tools.ReadWorkspaceFile("huge.txt"), Does.Contain($"larger than the {cap} reading limit"));
            });
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
