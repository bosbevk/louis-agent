using System.Diagnostics;
using LouisAgent.Testing.Secrets.StandIns;
using NUnit.Framework;

namespace LouisAgent.Testing.Secrets;

/// <summary>
/// A throwaway copy of a stack's scripts in a git clone of their own, under a REPOSITORIES_PATH, with stores of user
/// secrets in a home of its own and a folder outside both, so a script runs for real and touches nothing here.
/// </summary>
public sealed class StackClone : IDisposable
{
    /// <summary>How long a script may take, dotnet's first start included.</summary>
    private static readonly TimeSpan ScriptTimeout = TimeSpan.FromMinutes(2);

    private StackClone(string root)
    {
        Root = root;
        Repositories = Path.Combine(root, "repos");
        Clone = Path.Combine(Repositories, "clone");
        Home = Path.Combine(root, "home");
        Elsewhere = Path.Combine(root, "outside");
    }

    /// <summary>The folder everything of this test lives under.</summary>
    public string Root { get; }

    /// <summary>The folder the coding stack mounts as /repositories.</summary>
    public string Repositories { get; }

    /// <summary>The copy of the repository, a git clone of its own.</summary>
    public string Clone { get; }

    /// <summary>The home the stores are kept in, for dotnet and git alike.</summary>
    public string Home { get; }

    /// <summary>A folder outside every repository.</summary>
    public string Elsewhere { get; }

    /// <summary>
    /// Makes a fresh clone holding these files of the repository, each at its own path, or skips the test where
    /// pwsh, dotnet or git is missing and the machine isn't meant to have them.
    /// </summary>
    public static StackClone Create(params string[] copied)
    {
        foreach (string tool in new[] { "pwsh", "dotnet", "git" })
            Outside.Tool(IsOnPath(tool), $"{tool} isn't installed");

        var clone = new StackClone(Path.Combine(Path.GetTempPath(), $"stack-clone-{Guid.NewGuid():N}"));
        // A folder is copied with every file in it, as a module of several files is.
        var files = copied.SelectMany(path => Directory.Exists(Path.Combine(TestPaths.RepoRoot, path))
            ? Directory.GetFiles(Path.Combine(TestPaths.RepoRoot, path))
                .Select(file => Path.Combine(path, Path.GetFileName(file)))
            : [path]);
        foreach (string file in files)
        {
            string target = Path.Combine(clone.Clone, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(TestPaths.RepoRoot, file), target);
        }

        Directory.CreateDirectory(clone.Home);
        Directory.CreateDirectory(clone.Elsewhere);
        clone.Run("git", ["init", "--quiet", clone.Clone]);
        // A stand-in docker from the start, so no script ever asks the real one, and no container is running.
        clone.FakeDocker(0);
        return clone;
    }

    /// <summary>Variables every run is started with, as though the person's shell held them.</summary>
    public Dictionary<string, string> Inherited { get; } = [];

    /// <summary>The folder of stand-in programs, first on every run's PATH.</summary>
    private string StandIns => Path.Combine(Root, "stand-ins");

    /// <summary>
    /// Puts a stand-in docker first on the PATH (<see cref="StandInDocker"/>), ending a compose run with this exit
    /// code, with a running container that mounts this folder when one is given; listing or describing the running
    /// containers ends with the exit code given for it.
    /// </summary>
    public void FakeDocker(int exitCode, string? mounted = null, int listExit = 0, int describeExit = 0)
    {
        Directory.CreateDirectory(StandIns);
        string[] script = StandInDocker.Script(exitCode, mounted, listExit, describeExit);
        File.WriteAllLines(Path.Combine(StandIns, "docker.ps1"), script);
    }

    /// <summary>
    /// Puts a stand-in docker first on the PATH, with a stopped container that holds these mounts and these volumes
    /// to describe, each question ending with the exit code its answers give.
    /// </summary>
    public void FakeDocker(IReadOnlyList<StandInMount> mounts, IReadOnlyList<StandInVolume> volumes,
        StandInAnswers? answers = null)
    {
        Directory.CreateDirectory(StandIns);
        string[] script = StandInDocker.Script(0, mounts, volumes, answers ?? new StandInAnswers());
        File.WriteAllLines(Path.Combine(StandIns, "docker.ps1"), script);
    }

    /// <summary>
    /// Puts a stand-in az first on the PATH, so a script asks it and never Azure. It takes the place of an earlier
    /// one, and has been asked nothing yet.
    /// </summary>
    public void FakeAz(StandInAz az)
    {
        Directory.CreateDirectory(StandIns);
        File.Delete(Path.Combine(StandIns, StandInAz.AskedFile));
        File.WriteAllLines(Path.Combine(StandIns, "az.ps1"), StandInAz.Script);
        File.WriteAllText(Path.Combine(StandIns, StandInAz.AnswersFile), az.WriteAnswers());
    }

    /// <summary>Everything the stand-in az was asked or told to do, in order, or none when it wasn't.</summary>
    public string[] AzQuestions => ReadStandIn(StandInAz.AskedFile);

    /// <summary>The arguments the stand-in docker was started with, or none when it wasn't.</summary>
    public string[] DockerArgs => ReadStandIn("docker-args.txt");

    /// <summary>The secrets folders a door handed the stand-in docker, coding's then the sites', with a bar.</summary>
    public string DockerFolders => string.Join("", ReadStandIn("docker-env.txt"));

    /// <summary>The secrets folder the starter's door handed the stand-in docker.</summary>
    public string DockerStarterFolder => string.Join("", ReadStandIn("docker-starter.txt"));

    /// <summary>The repositories folder the stand-in docker was handed, mounted at /repositories.</summary>
    public string DockerRepositories => string.Join("", ReadStandIn("docker-repositories.txt"));

    /// <summary>The full path of a file or folder of the clone, given as the repository names it.</summary>
    public string InClone(string path) => Path.GetFullPath(Path.Combine(Clone, path));

    /// <summary>Writes a file of the clone, one line each, making its folder.</summary>
    public void WriteLines(string path, params string[] lines)
    {
        string file = InClone(path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, $"{string.Join('\n', lines)}\n");
    }

    /// <summary>Keeps these secrets in a store, where dotnet user-secrets looks for it on this machine.</summary>
    public void WriteStore(string store, string json)
    {
        string[] places =
        [
            Path.Combine(Home, "Microsoft", "UserSecrets", store),
            Path.Combine(Home, ".microsoft", "usersecrets", store)
        ];
        foreach (string place in places)
        {
            Directory.CreateDirectory(place);
            File.WriteAllText(Path.Combine(place, "secrets.json"), json);
        }
    }

    /// <summary>Runs a script of the clone with pwsh, as a person would, from a folder of its own.</summary>
    public ScriptRun RunScript(string path, params string[] args) =>
        Run("pwsh", ["-NoProfile", "-NonInteractive", "-File", InClone(path), .. args]);

    /// <summary>Runs a program in the test's root, with its home, stores and az's settings in this clone.</summary>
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
        // The developer may keep az's sign-in elsewhere, so a real az that a script reached is told to find none.
        start.Environment["AZURE_CONFIG_DIR"] = Path.Combine(Home, ".azure");
        start.Environment["NO_COLOR"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        // The stand-in programs come first on the PATH; then what the test hands on.
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";
        start.Environment["PATH"] = $"{StandIns}{Path.PathSeparator}{path}";
        foreach (var (key, value) in Inherited) start.Environment[key] = value;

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

    /// <summary>
    /// A file under the repositories holding a planted value, in a repository of its own when its folder is named
    /// "other".
    /// </summary>
    public string Plant(string under)
    {
        string file = Path.GetFullPath(Path.Combine(Repositories, under));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (under.StartsWith("other/", StringComparison.Ordinal))
            Run("git", ["init", "--quiet", Path.Combine(Repositories, "other")]);
        File.WriteAllText(file, "KEY=planted-value\n");
        return file;
    }

    /// <summary>A folder that leads to another: on Windows a junction, which needs no rights, else a link.</summary>
    public void MakeLink(string link, string target) => FolderLink.Make(link, target);

    /// <summary>Removes the clone and all it holds.</summary>
    public void Dispose()
    {
        // git marks its objects read-only, which Windows won't delete until they are writable again.
        foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, recursive: true);
    }

    /// <summary>A file the stand-in wrote, its lines, or none when it didn't run.</summary>
    private string[] ReadStandIn(string name)
    {
        string file = Path.Combine(StandIns, name);
        return File.Exists(file) ? File.ReadAllLines(file) : [];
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
