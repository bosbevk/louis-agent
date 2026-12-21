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
        process.WaitForExit();

        printed = $"{output.Result}\n{errors.Result}";
        return process.ExitCode == 0;
    }
}
