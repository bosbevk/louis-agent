using System.Text;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git.IntegrationTests.Secrets;

/// <summary>
/// A small repository in the temp folder with secret files of made-up values beside ordinary ones, and the git tools
/// that read it. It skips the test when git isn't installed, and removes itself afterwards.
/// </summary>
internal sealed class SecretRepository : IDisposable
{
    /// <summary>What every made-up secret value holds, so a test asks for one word.</summary>
    public const string Value = "made-up";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"git-patches-{Guid.NewGuid():N}");

    /// <summary>
    /// Makes the repository and its first commit: a <c>.env</c>, one in a folder with an umlaut, a
    /// <c>credentials.json</c>, and two ordinary files.
    /// </summary>
    public SecretRepository()
    {
        Directory.CreateDirectory(_root);
        Outside.Tool(Git("init", "-q", "-b", "main").ExitCode == 0, "git isn't installed");
        foreach (var (key, value) in new[]
                 {
                     ("user.email", "test@example.com"), ("user.name", "Test"), ("commit.gpgsign", "false"),
                     ("core.autocrlf", "false"), ("maintenance.auto", "false"), ("gc.auto", "0"),
                 })
            Git("config", key, value);

        Write("config/.env", Settings("first"));
        Write("ü/.env", Settings("first"));
        Write("credentials.json", Settings("first"));
        Write("notes.txt", "one\n");
        Write("readme.md", "Hello\n");
        Commit("Begin");

        var git = new GitRunner(_root, ChildAccount.Host);
        Changes = new GitChangeTools(git);
        History = new GitHistoryTools(git);
    }

    /// <summary>Where the repository is.</summary>
    public string Root => _root;

    /// <summary>The tools that read the working tree and the index.</summary>
    public GitChangeTools Changes { get; }

    /// <summary>The tools that read the history.</summary>
    public GitHistoryTools History { get; }

    /// <summary>A settings file's text: ten lines of made-up values, long enough for git to see a rename.</summary>
    public static string Settings(string which) =>
        string.Concat(Enumerable.Range(1, 10).Select(line => $"KEY{line}={Value}-{(line == 10 ? which : "same")}\n"));

    /// <summary>Writes a file as UTF-8 with no mark, its folder made when it isn't there.</summary>
    public void Write(string file, string content)
    {
        string path = Path.Combine(_root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>Deletes a file of the repository, one of git's own read-only ones too.</summary>
    public void Delete(string file)
    {
        string path = Path.Combine(_root, file);
        File.SetAttributes(path, FileAttributes.Normal);
        File.Delete(path);
    }

    /// <summary>Stages everything and commits it.</summary>
    public void Commit(string message)
    {
        Git("add", "-A");
        Git("commit", "-q", "-m", message);
    }

    /// <summary>Git run in the repository, for the test's own set-up.</summary>
    public ProcessRunner.Result Git(params string[] args) =>
        ProcessRunner.Run("git", args, _root, TimeSpan.FromSeconds(30), ChildAccount.Host);

    /// <summary>Removes the repository; git makes its object files read-only, so that is cleared first.</summary>
    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }
}
