using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace LouisAgent.Packages.IntegrationTests;

/// <summary>
/// Packs the framework once for every test of this namespace, into a folder of its own at a version no other run has,
/// and holds what the consumer tests share: the feed, the version, the root folder and the helpers that write and
/// build a project outside the repository.
/// </summary>
[SetUpFixture]
public class PackedFramework
{
    /// <summary>The .NET every project outside is built for, the framework's own.</summary>
    public const string TargetFramework = "net11.0";

    /// <summary>
    /// How much of the run's version is kept: <c>0.0.0-local.</c> and the first 16 hex digits of a new GUID.
    /// </summary>
    private const int VersionLength = 28;

    /// <summary>How long one dotnet run may take before it is stopped.</summary>
    private static readonly TimeSpan RunTimeLimit = TimeSpan.FromMinutes(10);

    /// <summary>The workflow that checks a release from the feed, whose jobs write the projects the tests build.</summary>
    private static readonly string ConsumeWorkflow =
        Path.Combine(TestPaths.RepoRoot, ".github/workflows/consume-packages.yml");

    /// <summary>
    /// How a line that writes one of a job's files ends: a quoted heredoc's word, or a bare one, whose file has holes
    /// the shell fills.
    /// </summary>
    private static readonly string[] HeredocWords = [" <<'EOF'", " <<EOF"];

    /// <summary>The run's own folder, the feed and the consumers in it.</summary>
    public static string Root { get; private set; } = null!;

    /// <summary>The version this run packs at, one no other run has.</summary>
    public static string PackedVersion { get; private set; } = null!;

    /// <summary>The folder the packages are packed into, the consumers' only feed of ours.</summary>
    public static string Feed { get; private set; } = null!;

    /// <summary>Packs the whole framework once, into a folder of its own, at a version only this run has.</summary>
    [OneTimeSetUp]
    public void Pack()
    {
        Root = Directory.CreateTempSubdirectory("louis-packages-").FullName;
        // Sixteen hex digits of a new GUID are enough that no two runs share a version.
        PackedVersion = $"0.0.0-local.{Guid.NewGuid():N}"[..VersionLength];
        Feed = Path.Combine(Root, "feed");
        RunDotnet(TestPaths.RepoRoot, "pack", "louis-agent-solution.sln", "-o", Feed,
            $"-p:MinVerVersionOverride={PackedVersion}");
    }

    /// <summary>Deletes the folder, whatever happened.</summary>
    [OneTimeTearDown]
    public void Tidy() => Directory.Delete(Root, recursive: true);

    /// <summary>The settings every console project outside shares: a program, on the framework's .NET.</summary>
    public static XElement BuildConsoleProperties() =>
        new("PropertyGroup", new XElement("OutputType", "Exe"), new XElement("TargetFramework", TargetFramework),
            new XElement("ImplicitUsings", "enable"), new XElement("Nullable", "enable"));

    /// <summary>
    /// The packages a project restored, each as "id/version", read from its <c>obj/project.assets.json</c>, where NuGet
    /// writes every library it resolved and whether it came as a package or a project.
    /// </summary>
    public static IReadOnlyList<string> ListRestoredPackages(string project)
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(project, "obj", "project.assets.json")));
        return
        [
            .. assets.RootElement.GetProperty("libraries").EnumerateObject()
                .Where(library => library.Value.GetProperty("type").GetString() == "package")
                .Select(library => library.Name)
        ];
    }

    /// <summary>
    /// The files a job of the Consume packages workflow writes, by their paths, read from its heredocs, so a project a
    /// test builds against today's code is the one that job restores from the feed and can't fall behind it.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ReadWorkflowFiles(string job)
    {
        string[] lines = ReadJobLines(job);
        var files = new Dictionary<string, string>();
        for (int at = 0; at < lines.Length; at++)
        {
            string? file = FindWrittenFile(lines[at]);
            if (file is null) continue;

            // The file is the lines after the one that starts it, up to its closing word.
            int end = Array.FindIndex(lines, at + 1, line => line.Trim() == "EOF");
            Assert.That(end, Is.GreaterThan(at + 1), $"the workflow's {file} has no closing EOF, or no lines");
            files[file] = Dedent(lines[(at + 1)..end]);
            at = end;
        }

        Assert.That(files, Is.Not.Empty, $"the workflow's {job} job writes no file");
        return files;
    }

    /// <summary>A job's lines as written: the ones under its two-space key, up to the next job's.</summary>
    private static string[] ReadJobLines(string job)
    {
        string[] lines =
        [
            .. File.ReadAllLines(ConsumeWorkflow).SkipWhile(line => line != $"  {job}:")
                .Skip(1).TakeWhile(line => !IsJobKey(line))
        ];
        Assert.That(lines, Is.Not.Empty, $"the workflow has no {job} job");
        return lines;
    }

    /// <summary>A job's own key line: indented two spaces under <c>jobs:</c>, and no deeper.</summary>
    private static bool IsJobKey(string line) =>
        line.StartsWith("  ") && !line.StartsWith("   ") && line.Trim() != "";

    /// <summary>The file a line writes, as <c>cat > Night.cs &lt;&lt;'EOF'</c> writes Night.cs, or none.</summary>
    private static string? FindWrittenFile(string line)
    {
        const string start = "cat > ";
        string trimmed = line.Trim();
        string? word = HeredocWords.FirstOrDefault(trimmed.EndsWith);
        return trimmed.StartsWith(start) && word is not null ? trimmed[start.Length..^word.Length] : null;
    }

    /// <summary>The lines with their shared indent taken off, a blank one left empty, joined as one text.</summary>
    private static string Dedent(string[] lines)
    {
        var written = lines.Where(line => line.Trim().Length > 0).ToList();
        int indent = written.Min(line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select(line => line.Length > indent ? line[indent..] : ""));
    }

    /// <summary>A nuget.config that knows only the folder of packages and nuget.org.</summary>
    public static void WriteSources(string project, string feed)
    {
        var sources = new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "framework"), new XAttribute("value", feed)),
            new XElement("add", new XAttribute("key", "nuget.org"),
                new XAttribute("value", "https://api.nuget.org/v3/index.json")));
        new XElement("configuration", sources).Save(Path.Combine(project, "nuget.config"));
    }

    /// <summary>
    /// Runs dotnet with its arguments as a list and hands back what it printed, failing with it if it failed.
    /// </summary>
    public static string RunDotnet(string folder, params string[] arguments)
    {
        bool succeeded = TryRunDotnet(folder, out string printed, arguments);
        Assert.That(succeeded, Is.True, $"dotnet {string.Join(' ', arguments)}\n{printed}");
        return printed;
    }

    /// <summary>
    /// Runs dotnet with its arguments as a list, for a run that is meant to fail too, and hands back what it printed.
    /// No build helper is left behind: MSBuild otherwise keeps a worker alive for 15 minutes, and that worker holds our
    /// output pipes open, so reading them doesn't end until the worker does.
    /// </summary>
    public static bool TryRunDotnet(string folder, out string printed, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        start.ArgumentList.Add("-nodeReuse:false");

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();

        // A run that never ends is stopped with the processes it started, and fails naming its command.
        if (!process.WaitForExit(RunTimeLimit))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            Assert.Fail($"dotnet {string.Join(' ', arguments)} ran past {RunTimeLimit} and was stopped");
        }

        process.WaitForExit();
        printed = $"{output.Result}\n{errors.Result}";
        return process.ExitCode == 0;
    }
}
