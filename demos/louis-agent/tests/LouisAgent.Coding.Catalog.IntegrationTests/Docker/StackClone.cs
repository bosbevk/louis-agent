using System.Diagnostics;
using LouisAgent.Testing;

namespace LouisAgent.Coding.Catalog.IntegrationTests.Docker;

/// <summary>
/// A throwaway copy of the stack's scripts in a git clone of their own, under a REPOSITORIES_PATH, with a store of
/// user secrets in a home of its own and a folder outside both, so a script runs for real and touches nothing here.
/// </summary>
internal sealed class StackClone : IDisposable
{
    /// <summary>The store the coding programs share, as the script names it.</summary>
    public const string Store = "louis-agent";

    /// <summary>How long a script may take, dotnet's first start included.</summary>
    private static readonly TimeSpan ScriptTimeout = TimeSpan.FromMinutes(2);

    /// <summary>The files copied from the repository, each to the same place in the clone.</summary>
    private static readonly string[] Copied =
        ["demos/louis-agent/docker/settings.ps1", "src/tools/StackSecrets/StackSecrets.psm1"];

    private StackClone(string root)
    {
        Root = root;
        Repositories = Path.Combine(root, "repos");
        Clone = Path.Combine(Repositories, "clone");
        Home = Path.Combine(root, "home");
        Outside = Path.Combine(root, "outside");
    }

    /// <summary>The folder everything of this test lives under.</summary>
    public string Root { get; }

    /// <summary>The folder the stack mounts as /repositories.</summary>
    public string Repositories { get; }

    /// <summary>The copy of the repository, a git clone of its own.</summary>
    public string Clone { get; }

    /// <summary>The home the store is kept in, for dotnet and git alike.</summary>
    public string Home { get; }

    /// <summary>A folder outside every repository.</summary>
    public string Outside { get; }

    /// <summary>The stack's config folder in the clone.</summary>
    public string Config => Path.Combine(Clone, "demos", "louis-agent", "config");

    /// <summary>
    /// Makes a fresh clone, or skips the test where pwsh, dotnet or git is missing and the machine isn't meant to
    /// have them.
    /// </summary>
    public static StackClone Create()
    {
        foreach (string tool in new[] { "pwsh", "dotnet", "git" })
            LouisAgent.Testing.Outside.Tool(IsOnPath(tool), $"{tool} isn't installed");

        var clone = new StackClone(Path.Combine(Path.GetTempPath(), $"stack-clone-{Guid.NewGuid():N}"));
        foreach (string file in Copied)
        {
            string target = Path.Combine(clone.Clone, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(TestPaths.RepoRoot, file), target);
        }

        Directory.CreateDirectory(clone.Config);
        Directory.CreateDirectory(clone.Home);
        Directory.CreateDirectory(clone.Outside);
        clone.Run("git", ["init", "--quiet", clone.Clone]);
        return clone;
    }

    /// <summary>Writes the stack's config/.env, one line each.</summary>
    public void WriteEnv(params string[] lines) =>
        File.WriteAllText(Path.Combine(Config, ".env"), string.Join('\n', lines) + "\n");

    /// <summary>Keeps these secrets in the store, where dotnet user-secrets looks on this machine.</summary>
    public void WriteStore(string json)
    {
        string[] places =
        [
            Path.Combine(Home, "Microsoft", "UserSecrets", Store),
            Path.Combine(Home, ".microsoft", "usersecrets", Store)
        ];
        foreach (string place in places)
        {
            Directory.CreateDirectory(place);
            File.WriteAllText(Path.Combine(place, "secrets.json"), json);
        }
    }

    /// <summary>Runs the stack's settings script, as a person would, from a folder of its own.</summary>
    public ScriptRun RunSettings(params string[] args) =>
        Run("pwsh", ["-NoProfile", "-NonInteractive", "-File",
            Path.Combine(Clone, "demos", "louis-agent", "docker", "settings.ps1"), ..args]);

    /// <summary>Runs a program in the test's root, with its home and store pointed at this clone's.</summary>
    public ScriptRun Run(string program, IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (string arg in args) start.ArgumentList.Add(arg);

        // dotnet user-secrets reads APPDATA on Windows and HOME elsewhere; git reads HOME for its own settings.
        start.Environment["APPDATA"] = Home;
        start.Environment["HOME"] = Home;
        start.Environment["USERPROFILE"] = Home;
        start.Environment["NO_COLOR"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(ScriptTimeout))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"{program} ran past {ScriptTimeout}.");
        }

        return new ScriptRun(process.ExitCode, output.Result, error.Result);
    }

    /// <summary>Removes the clone and all it holds.</summary>
    public void Dispose()
    {
        // git marks its objects read-only, which Windows won't delete until they are writable again.
        foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, recursive: true);
    }

    /// <summary>Whether a program of this name is on the PATH, with any of Windows' endings.</summary>
    private static bool IsOnPath(string program)
    {
        string[] endings = OperatingSystem.IsWindows() ? [".exe", ".cmd", ".bat"] : [""];
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";
        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Any(folder => endings.Any(ending => File.Exists(Path.Combine(folder, $"{program}{ending}"))));
    }
}

/// <summary>How a script ended: its exit code, and what it wrote to stdout and to stderr.</summary>
internal sealed record ScriptRun(int ExitCode, string Output, string Error);
