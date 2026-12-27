using LouisAgent.Abstractions.Guardrails.Workspace;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Testing.Secrets;

namespace LouisAgent.Packs.Files.IntegrationTests;

/// <summary>Workspace readers keep ordinary files readable and skip unsafe filesystem entries.</summary>
[Category("Integration")]
public class WorkspaceFileReadTests
{
    /// <summary>Both workspace readers return promptly without opening a FIFO for a blocking read.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AWorkspacePipe_DoesNotBlock(bool search)
    {
        Outside.Tool(OperatingSystem.IsLinux(), "named pipes in the Linux filesystem");
        string root = Directory.CreateTempSubdirectory().FullName;
        string fifo = Path.Combine(root, "pipe.txt");
        try
        {
            File.WriteAllText(Path.Combine(root, "regular.txt"), "a workspace match");
            var made = ProcessRunner.Run("mkfifo", [fifo], root, TimeSpan.FromSeconds(3), ChildAccount.Host);
            Assert.That(made.ExitCode, Is.Zero, made.Output);
            var files = new WorkspaceFileTools(root);
            Assert.That(files.ReadWorkspaceFile("regular.txt"), Is.EqualTo("a workspace match"));
            var read = Task.Run(() => search
                ? new WorkspaceSearchTools(root, ChildAccount.Host).SearchWorkspace("match", includeIgnored: true)
                : files.ReadWorkspaceFile("pipe.txt"));
            try
            {
                string result = await read.WaitAsync(TimeSpan.FromSeconds(2));
                if (search) Assert.That(result, Does.Contain("regular.txt").And.Not.Contain("pipe.txt"));
                else Assert.That(result, Does.Contain("pipe.txt").And.Not.Empty);
            }
            finally
            {
                if (!read.IsCompleted) File.Open(fifo, FileMode.Open, FileAccess.ReadWrite).Dispose();
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A secret file asked for by the short name Windows gives it beside its own is refused as the secret it is, while
    /// an ordinary file's short name reads the file.
    /// </summary>
    [TestCase(".env", "ENV~1")]
    [TestCase("credentials.json", "CREDEN~1.JSO")]
    [Platform(Include = "Win", Reason = "Only Windows gives a file a short name.")]
    public void ASecretsShortName_IsRefused(string name, string shortName)
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(root, name), "KEY=made-up");
            File.WriteAllText(Path.Combine(root, "readme-first.txt"), "an ordinary file");
            Outside.Tool(File.Exists(Path.Combine(root, shortName)), "This drive makes no short names");
            var files = new WorkspaceFileTools(root);

            Assert.That(files.ReadWorkspaceFile(shortName), Is.EqualTo(files.ReadWorkspaceFile(name)));
            Assert.That(files.ReadWorkspaceFile(shortName), Does.Not.Contain("made-up"));
            Assert.That(files.ReadWorkspaceFile("README~1.TXT"), Is.EqualTo("an ordinary file"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A linked folder is refused for both the direct read and search.</summary>
    [Test]
    public void ALinkedFolder_IsRefused()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        string target = Directory.CreateTempSubdirectory().FullName;
        string link = Path.Combine(root, "linked");
        try
        {
            File.WriteAllText(Path.Combine(target, "outside.txt"), "outside the workspace");
            FolderLink.Make(link, target);
            using FileStream? opened = WorkspaceRead.Open(root, Path.Combine(link, "outside.txt"));
            Assert.That(opened, Is.Null);
            var tools = new WorkspaceFileTools(root);
            Assert.That(() => tools.ReadWorkspaceFile("linked/outside.txt"), Throws.ArgumentException);
            string search = new WorkspaceSearchTools(root, ChildAccount.Host)
                .SearchWorkspace("outside", includeIgnored: true);
            Assert.That(search, Does.Not.Contain("outside.txt"));
        }
        finally
        {
            if (Directory.Exists(link)) FolderLink.Remove(link);
            Directory.Delete(root);
            Directory.Delete(target, recursive: true);
        }
    }
}
