using System.Xml.Linq;
using LouisAgent.Core.Tests.Layout.Reading;
using LouisAgent.Core.Tests.RepeatedNames.Scanning;

namespace LouisAgent.Core.Tests.Projects;

/// <summary>
/// The framework ships as packages, the projects a product builds on and no other, each versioned by tags of its own
/// name (MinVer), all under the framework's licence.
/// </summary>
public class PackagesTests
{
    /// <summary>
    /// The projects packed as packages: what a product outside the repository builds on, and the sample agent that
    /// proves an agent installs from them.
    /// </summary>
    private static readonly string[] Packages =
    [
        "LouisAgent.Agents.Sample",
        "LouisAgent.Choices", "LouisAgent.Abstractions", "LouisAgent.Core", "LouisAgent.Core.Anthropic",
        "LouisAgent.Core.Mcp", "LouisAgent.Core.Ollama", "LouisAgent.Core.OpenAi", "LouisAgent.Core.Telemetry",
        "LouisAgent.Core.Web",
        "LouisAgent.Core.Web.Abstractions",
        "LouisAgent.SessionStream", "LouisAgent.Accounts", "LouisAgent.Accounts.Contracts",
        "LouisAgent.Accounts.Hosting", "LouisAgent.Api",
        "LouisAgent.Api.Contracts", "LouisAgent.Cli", "LouisAgent.Web", "LouisAgent.Web.Accounts",
        "LouisAgent.Web.Themes",
        "LouisAgent.Diagrams", "LouisAgent.Diagrams.Engine", "LouisAgent.Packs.Calculator",
        "LouisAgent.Packs.DotNet", "LouisAgent.Packs.Files", "LouisAgent.Packs.Git", "LouisAgent.Packs.Shell",
        "LouisAgent.Packs.Web", "LouisAgent.Testing", "LouisAgent.Web.Testing",
        "LouisAgent.Abstractions.Testing",
        "LouisAgent.Evals.Contracts", "LouisAgent.Evals", "LouisAgent.Api.Evals", "LouisAgent.Api.Evals.Testing"
    ];

    /// <summary>
    /// Each eval package and the only projects it shows its internals to: its own tests, and nobody else.
    /// </summary>
    private static readonly Dictionary<string, string[]> EvalFriends = new()
    {
        ["LouisAgent.Evals.Contracts"] = [],
        ["LouisAgent.Evals"] = ["LouisAgent.Evals.Tests", "LouisAgent.Evals.IntegrationTests"],
        ["LouisAgent.Api.Evals"] = ["LouisAgent.Api.Evals.Tests"],
        ["LouisAgent.Api.Evals.Testing"] = []
    };

    /// <summary>The shared build file a package that holds Sass carries, beside the web projects it serves.</summary>
    private const string FrameworkSassFile = "src/web/FrameworkSass.props";

    /// <summary>The line by which a project says it is a package.</summary>
    private const string PackageMark = "<IsPackable>true</IsPackable>";

    /// <summary>The script that works out what a merge releases.</summary>
    private const string ReleaseFinder = ".github/scripts/find-releases.sh";

    /// <summary>The items a package ships without being told to: compiled into its DLL, or its content.</summary>
    private static readonly string[] ItemsShippedUnasked = ["Compile", "EmbeddedResource", "Content"];

    /// <summary>Every project file under the repository's three roots.</summary>
    private static IEnumerable<string> ProjectPaths() =>
        SourceTree.Roots
            .SelectMany(root => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "*.csproj",
                SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    /// <summary>
    /// Every project file, by its name and its text; a sample the coding agent works on may stand twice, so a name is
    /// not a key.
    /// </summary>
    private static List<KeyValuePair<string, string>> ReadProjects() =>
    [
        .. ProjectPaths()
            .Select(file => KeyValuePair.Create(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)))
    ];

    /// <summary>The listed say they are packages, and no other project does.</summary>
    [Test]
    public void TheListed_AndNoOther_ArePackable()
    {
        var packable = ReadProjects().Where(project => project.Value.Contains(PackageMark))
            .Select(project => project.Key);

        Assert.That(packable, Is.EquivalentTo(Packages));
    }

    /// <summary>
    /// A package reaches only what a product can restore: each project it references is a package too, and none is
    /// kept private, which would leave that project's DLL out of the package.
    /// </summary>
    [Test]
    public void EveryPackage_ReferencesOnlyPackages()
    {
        var packable = ReadProjects().Where(project => project.Value.Contains(PackageMark)).ToList();
        var packages = packable.Select(project => project.Key).ToHashSet(StringComparer.Ordinal);
        var outside = packable
            .SelectMany(project => ProjectFile.Parse(project.Value, project.Key).References)
            .Where(reference => reference.IsPrivate || !packages.Contains(reference.Target))
            .Select(reference => reference.ToString());

        Assert.That(outside, Is.Empty, "a package references a project that isn't a package, or keeps one private");
    }

    /// <summary>
    /// An eval package shows its internals to its own tests only, so a product that takes it can't be named a friend
    /// by mistake.
    /// </summary>
    [Test]
    public void EachEvalPackage_ShowsItsInternalsOnlyToItsTests()
    {
        var projects = ReadProjects();

        foreach (var (package, friends) in EvalFriends)
        {
            var shown = XDocument.Parse(projects.First(project => project.Key == package).Value)
                .Descendants("InternalsVisibleTo")
                .Select(item => (string?)item.Attribute("Include"));

            Assert.That(shown, Is.EquivalentTo(friends), $"{package} shows its internals to its own tests alone");
        }
    }

    /// <summary>
    /// The message checks stand apart from the shared fakes so a product outside takes them without core or a test
    /// framework: the project file's own items are one project, the contracts, and no package.
    /// </summary>
    [Test]
    public void TheMessageChecks_ReferenceOnlyTheContracts()
    {
        string path = Path.Combine(TestPaths.RepoRoot, "src", "tests", "shared", "LouisAgent.Abstractions.Testing",
            "LouisAgent.Abstractions.Testing.csproj");
        string text = File.Exists(path) ? File.ReadAllText(path) : "<Project />";
        var references = ProjectFile.Parse(text, SourceTree.Relative(path)).Dependencies
            .Where(dependency => dependency.Kind is DependencyKind.ProjectReference or DependencyKind.PackageReference)
            .Select(dependency => $"{dependency.Kind} {dependency.Target}").ToList();

        Assert.That(references, Is.EqualTo(new[] { $"{DependencyKind.ProjectReference} LouisAgent.Abstractions" }),
            "the message checks reference the contracts alone, no other project and no package");
    }

    /// <summary>
    /// Each package is released by tags of its own name and a dash, as <c>LouisAgent.Core-0.1.0</c>: the prefix is
    /// the project's name, which ADR 0129 makes the package's, so one line sets it for all of them and no project sets
    /// one of its own.
    /// </summary>
    [Test]
    public void EachPackage_IsTaggedByItsOwnName()
    {
        string targets = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "Directory.Build.targets"));
        var ownPrefix = ReadProjects().Where(project => project.Value.Contains("<MinVerTagPrefix>"))
            .Select(project => project.Key);

        Assert.Multiple(() =>
        {
            Assert.That(targets, Does.Contain("<MinVerTagPrefix>$(MSBuildProjectName)-</MinVerTagPrefix>"));
            Assert.That(ownPrefix, Is.Empty);
        });
    }

    /// <summary>
    /// A package is released when its source changes, so a file it ships from outside its own folder is on the release
    /// finder's list, and the list names nothing else.
    /// </summary>
    [Test]
    public void EveryFileAPackageShipsFromOutsideItsFolder_CountsAsItsSource()
    {
        var shipped = ProjectPaths()
            .Where(path => File.ReadAllText(path).Contains(PackageMark))
            .SelectMany(ReadOutsideSources);
        var listed = File.ReadLines(Path.Combine(TestPaths.RepoRoot, ReleaseFinder))
            .SkipWhile(line => line != "outside_sources=(").Skip(1)
            .TakeWhile(line => line != ")")
            .Select(line => line.Trim().Trim('"'));

        Assert.That(listed, Is.EquivalentTo(shipped),
            $"outside_sources in {ReleaseFinder} lists each package and the file it ships from outside its folder");
    }

    /// <summary>
    /// What a package's project file ships from outside its folder, each as the package's name, a space and the path
    /// from the repository's root.
    /// </summary>
    private static IEnumerable<string> ReadOutsideSources(string path)
    {
        string folder = SourceTree.Relative(Path.GetDirectoryName(path)!);
        return XDocument.Load(path).Descendants()
            .Where(IsShipped)
            .SelectMany(item => ((string?)item.Attribute("Include") ?? "")
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Select(include => ResolveFrom(folder, include))
            .Where(source => !source.StartsWith($"{folder}/", StringComparison.Ordinal))
            .Select(source => $"{Path.GetFileNameWithoutExtension(path)} {source}");
    }

    /// <summary>Whether a project file's item goes into the package, by its own word or by its kind.</summary>
    private static bool IsShipped(XElement item) =>
        ((string?)item.Attribute("Pack") ?? (string?)item.Element("Pack")) is { } pack
            ? pack.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)
            : ItemsShippedUnasked.Contains(item.Name.LocalName);

    /// <summary>An item's path from the repository's root.</summary>
    private static string ResolveFrom(string folder, string include)
    {
        // A path built from a property can't be followed here, so it is kept as written, which counts as outside.
        if (include.Contains("$(")) return include;
        return SourceTree.Relative(
            Path.GetFullPath(Path.Combine(TestPaths.RepoRoot, folder, include.Replace('\\', '/'))));
    }

    /// <summary>
    /// The shared settings make a project no package unless it says so, name the licence by its SPDX name, version
    /// each package by its own tags alone, and give MinVer only to what is packed.
    /// </summary>
    [Test]
    public void TheSharedSettings_NameTheLicence_AndKeepEachVersionItsOwn()
    {
        string props = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "Directory.Build.props"));
        string targets = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "Directory.Build.targets"));

        Assert.Multiple(() =>
        {
            Assert.That(props, Does.Contain("<IsPackable>false</IsPackable>"));
            Assert.That(props,
                Does.Contain("<PackageLicenseExpression>MIT</PackageLicenseExpression>"));
            Assert.That(props, Does.Contain("<MinVerIgnoreHeight>true</MinVerIgnoreHeight>"));
            Assert.That(targets, Does.Contain("Condition=\"'$(IsPackable)' == 'true'\""));
            Assert.That(ProjectFile.Parse(targets, "Directory.Build.targets").Dependencies
                .Where(dependency => dependency.Kind == DependencyKind.PackageReference)
                .Select(dependency => dependency.Target), Does.Contain("MinVer"));
        });
    }

    /// <summary>
    /// A package that holds Sass carries it, under <c>sass/</c>, with the shared build file a site's build runs, so a
    /// site outside this repository compiles the framework's Sass as one inside does.
    /// </summary>
    [Test]
    public void APackageWithSass_CarriesIt_AndTheFileThatUnpacksIt()
    {
        string targets = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "Directory.Build.targets"));

        Assert.Multiple(() =>
        {
            Assert.That(targets, Does.Contain("Include=\"Styles/**/*.scss\" Pack=\"true\" PackagePath=\"sass/"));
            Assert.That(targets, Does.Contain("PackagePath=\"buildTransitive/$(PackageId).props\""));
            Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, FrameworkSassFile)), Is.True);
        });
    }

    /// <summary>
    /// The shared build file gathers every framework package's Sass in one list and copies it into the site's
    /// <c>obj/framework-sass/</c> before the Sass compiler runs, so two packages never fight over one target.
    /// </summary>
    [Test]
    public void TheUnpacking_GathersEveryPackagesSass_BeforeTheCompilerRuns()
    {
        string path = Path.Combine(TestPaths.RepoRoot, FrameworkSassFile);
        string unpack = File.Exists(path) ? File.ReadAllText(path) : "";

        Assert.Multiple(() =>
        {
            Assert.That(unpack,
                Does.Contain("<FrameworkSass Include=\"$(MSBuildThisFileDirectory)../sass/**/*.scss\""));
            Assert.That(unpack, Does.Contain("BeforeTargets=\"Compile Sass\""));
            Assert.That(unpack, Does.Contain("$(BaseIntermediateOutputPath)framework-sass/%(RecursiveDir)"));
        });
    }
}
