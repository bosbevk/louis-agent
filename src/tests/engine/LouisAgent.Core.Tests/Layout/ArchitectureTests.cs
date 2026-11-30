using LouisAgent.Composition.Tools;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Packs;
using System.Text.RegularExpressions;
using LouisAgent.Core.Tests.RepeatedNames.Scanning;
using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Layout;

/// <summary>
/// Keeps the shape of the code the way the docs promise: core split into folders by concern, a namespace per folder,
/// one type per file, dependencies one way, and the engine, the packs, the identities and the check contract each
/// referencing only what they may. It reads the source files, so it checks what a reviewer would read.
/// </summary>
/// <remarks>
/// Architecture tests as a fence: a rule held by a test can't drift the way a rule held only by a doc does.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0010-folders-by-concern.md">ADR 0010: folders by concern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
public partial class ArchitectureTests
{
    private const string RootNamespace = "LouisAgent.Core";

    // A folder may use its own layer and the ones below; Tools never uses Llm (a tool doesn't call a model).
    private static readonly Dictionary<string, int> Layers = new()
    {
        ["Config"] = 0,
        ["Messages"] = 0,
        ["Logging"] = 0,
        ["Guardrails"] = 1,
        ["Llm"] = 2,
        ["Delegation"] = 2,
        ["Web"] = 2,
        ["Sessions"] = 2,
        ["Prompting"] = 2,
        ["Usage"] = 2,
        ["Pricing"] = 2,
        ["Protocols"] = 2,
        ["Telemetry"] = 2,
        ["Agent"] = 3,
        ["Hosting"] = 4,
    };

    // The layout's known violations, a ratchet: a new violation fails, and so does an entry that no longer violates,
    // so the list can only shrink. Empty since CL1 moved the last folder.
    private static readonly HashSet<string> Pending =
    [
    ];

    /// <summary>Core's layout holds: no file breaks it unless it's on the known list.</summary>
    [Test]
    public void NoViolations_BeyondThePendingList()
    {
        List<string> unexpected = Violations().Where(v => !Pending.Contains(v)).ToList();

        Assert.That(unexpected, Is.Empty,
            "Layout violations (src/docs/CLAUDE.md, Project layout):\n" + string.Join("\n", unexpected));
    }

    /// <summary>A fixed violation leaves the known list, so the list only ever shrinks.</summary>
    [Test]
    public void ThePendingList_OnlyHoldsRealViolations()
    {
        HashSet<string> current = Violations().ToHashSet();
        List<string> fixedAlready = Pending.Where(p => !current.Contains(p)).ToList();

        Assert.That(fixedAlready, Is.Empty,
            "No longer violations; remove them from Pending:\n" + string.Join("\n", fixedAlready));
    }

    /// <summary>A global using of a layer above breaks the layers, as a plain one does.</summary>
    [Test]
    public void AGlobalUsingOfAHigherLayer_BreaksTheLayers()
    {
        var code = CodeFile.Parse(
            """
            global using LouisAgent.Core.Hosting;

            namespace LouisAgent.Core.Config;

            public sealed class Sample;
            """, "Config/Sample.cs");

        Assert.That(LayerBreaks("Config/Sample.cs", code, []), Has.One.Contains("uses Hosting (layer 4)"));
    }

    /// <summary>A project's Using item of a layer above reaches every file, and breaks the layers in each.</summary>
    [Test]
    public void AProjectUsingOfAHigherLayer_BreaksTheLayers()
    {
        var code = CodeFile.Parse("namespace LouisAgent.Core.Config;\n\npublic sealed class Sample;",
            "Config/Sample.cs");
        Dependency[] projectUsings = [new("LouisAgent.Core.Agent", DependencyKind.ProjectUsing, "Core.csproj:9")];

        Assert.That(LayerBreaks("Config/Sample.cs", code, projectUsings), Has.One.Contains("uses Agent (layer 3)"));
    }

    /// <summary>A name of a layer above written out in full, with no using, breaks the layers too.</summary>
    [Test]
    public void AWrittenOutNameOfAHigherLayer_BreaksTheLayers()
    {
        var code = CodeFile.Parse(
            """
            namespace LouisAgent.Core.Config;

            public sealed class Sample
            {
                private LouisAgent.Core.Hosting.AgentHost? _host;
            }
            """, "Config/Sample.cs");

        Assert.That(LayerBreaks("Config/Sample.cs", code, []), Has.One.Contains("uses Hosting (layer 4)"));
    }

    /// <summary>An alias of one of Prompting's subfolders, at Prompting's top, uses what is below it.</summary>
    [Test]
    public void AnAliasOfAPromptingSubfolder_AtTheTop_IsFound()
    {
        var code = CodeFile.Parse(
            """
            using Roles = LouisAgent.Core.Prompting.Roles;

            namespace LouisAgent.Core.Prompting;

            public sealed class Sample;
            """, "Sample.cs");

        Assert.That(PromptingBreaks("Sample.cs", code, [], new HashSet<string> { "Roles", "Messages" }),
            Is.EqualTo(new[] { "Prompting/Sample.cs uses Prompting.Roles" }));
    }

    /// <summary>A pack's name written out in core, or a static using of one, is a pack in core.</summary>
    [Test]
    public void APackNamedInCore_WithNoPlainUsing_IsFound()
    {
        var code = CodeFile.Parse(
            """
            using static LouisAgent.Identities.Coding.CodingIdentity;

            namespace LouisAgent.Core.Agent;

            public sealed class Sample
            {
                private LouisAgent.Packs.Web.Pages.Reader? _reader;
            }
            """, "Agent/Sample.cs");

        Assert.That(PackOrIdentity(code.Dependencies).Select(dependency => dependency.Target),
            Is.EqualTo(new[] { "LouisAgent.Identities.Coding.CodingIdentity", "LouisAgent.Packs.Web.Pages.Reader" }));
    }

    /// <summary>
    /// Walks every file in core and says what's out of place: the wrong namespace, two types in one file, a folder
    /// that isn't a concern, or a folder that uses one above it.
    /// </summary>
    private static IEnumerable<string> Violations()
    {
        foreach (var code in CoreCode.Value)
        {
            string folder = FolderOf(code.Where);
            string concern = folder.Split('/')[0];

            string expected = folder.Length == 0 ? RootNamespace : $"{RootNamespace}.{folder.Replace('/', '.')}";
            if (code.Namespace != expected)
                yield return $"{code.Where}: namespace {code.Namespace ?? "(none)"}, expected {expected}";

            if (code.TopLevelTypes.Count > 1)
                yield return $"{code.Where}: {code.TopLevelTypes.Count} top-level types, one per file";

            if (!Layers.ContainsKey(concern))
                yield return $"{code.Where}: '{(folder.Length == 0 ? "(root)" : concern)}' isn't a concern folder";

            foreach (string layerBreak in LayerBreaks(code.Where, code, CoreProject.Value.Usings))
                yield return layerBreak;
        }
    }

    /// <summary>Every C# file of core, each read once for all the rules that ask it, by its path inside core.</summary>
    private static readonly Lazy<IReadOnlyList<CodeFile>> CoreCode = new(() =>
        Directory.EnumerateFiles(CorePath, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(CorePath, path).Replace('\\', '/'))
            .Where(file => !file.StartsWith("bin/") && !file.StartsWith("obj/"))
            .Order(StringComparer.Ordinal)
            .Select(file => CodeFile.Parse(File.ReadAllText(Path.Combine(CorePath, file)), file))
            .ToList());

    /// <summary>Core's project file, with the build files above it, for the usings it gives every file.</summary>
    private static readonly Lazy<ProjectFile> CoreProject =
        new(() => ProjectFile.For(Path.Combine(CorePath, "LouisAgent.Core.csproj")));

    /// <summary>Where core's source is.</summary>
    private static string CorePath => Path.Combine(TestPaths.RepoRoot, "src", "engine", "LouisAgent.Core");

    /// <summary>The folder a file inside core sits in, with forward slashes; the root is empty.</summary>
    private static string FolderOf(string file) => Path.GetDirectoryName(file)!.Replace('\\', '/');

    /// <summary>
    /// Inside Prompting/, the top never uses its subfolders, and Providers/ and Roles/ use only the top, never each
    /// other, so no cycle hides under the layers.
    /// </summary>
    /// <remarks>
    /// SkillFiles once used RoleCatalog while RoleCatalog read SkillFileSource, a cycle the layer rule can't see
    /// (CL13). Two folders every part may use: Messages/, because its enums are texts, not code under test, and
    /// Languages/, a leaf that uses nothing of core (the script languages a skill may be in). This is for Prompting
    /// only: elsewhere a factory at a seam's top (Tools/Shops) may create its providers.
    /// </remarks>
    [Test]
    public void InsidePrompting_TheTopUsesNothingBelow_AndItsFoldersOnlyTheTop()
    {
        string prompting = Path.Combine(CorePath, "Prompting");
        var subfolders = Directory.EnumerateDirectories(prompting).Select(Path.GetFileName).OfType<string>()
            .ToHashSet();
        var found = CoreCode.Value
            .Where(code => code.Where.StartsWith("Prompting/", StringComparison.Ordinal))
            .SelectMany(code => PromptingBreaks(code.Where["Prompting/".Length..], code, CoreProject.Value.Usings,
                subfolders))
            .ToList();

        Assert.That(found, Is.Empty,
            "Prompting/: the top uses nothing below it except Messages/ and Languages/; " +
            "Providers/ and Roles/ use only the top, Messages/ and Languages/");
    }

    /// <summary>
    /// Core starts a process from a list of arguments, never one command-line string, so a value from the model can't
    /// be split into extra arguments.
    /// </summary>
    /// <remarks>
    /// Setting ProcessStartInfo.Arguments is the one way to build such a string, so this fails on it anywhere in core
    /// (FX19). Other types have an Arguments property too, so only a file that starts a process is read.
    /// </remarks>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
    [Test]
    public void NoFileInCore_BuildsAProcessCommandLineAsOneString()
    {
        var found = CoreCode.Value.Where(code => code.SetsProcessArguments).Select(code => code.Where).ToList();

        Assert.That(found, Is.Empty,
            "Builds a command line as one string (ADR 0004); use ProcessRunner's argument list:\n" +
            string.Join("\n", found));
    }

    // ---- CL15: the cut. Core is the engine and names no identity, pack or product; a pack references no other pack
    // and no identity (ADR 0027); and core's model-visible text names no product, held by a ratchet like
    // Pending's. ----

    /// <summary>
    /// The engine never reaches for an identity or a pack, by reference or by namespace; the contracts are what they
    /// share.
    /// </summary>
    [Test]
    public void Core_ReferencesNoIdentityOrPack()
    {
        Assert.That(PackOrIdentity(CoreProject.Value.Dependencies).Select(found => found.ToString()), Is.Empty,
            "core's csproj references an identity or a pack, or gives every file a using of one");

        var named = CoreCode.Value.SelectMany(code => PackOrIdentity(code.Dependencies))
            .Select(found => found.ToString())
            .ToList();
        Assert.That(named, Is.Empty, "core names an identity's or a pack's namespace");
    }

    /// <summary>A pack stands on its own: it never references another pack or an identity.</summary>
    [Test]
    public void NoPack_ReferencesAnotherPack_OrAnIdentity()
    {
        // The rule on a fixture, read as text (never a loose csproj the build would pick up), then on every pack on
        // disk.
        const string offending =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\..\LouisAgent.Core\LouisAgent.Core.csproj" />
                <ProjectReference Include="..\LouisAgent.Packs.Files\LouisAgent.Packs.Files.csproj" />
                <ProjectReference Include="..\..\identities\LouisAgent.Identities.An\LouisAgent.Identities.An.csproj" />
              </ItemGroup>
            </Project>
            """;
        Assert.That(ForbiddenReferences(offending),
            Is.EqualTo(new[]
            {
                @"..\LouisAgent.Packs.Files\LouisAgent.Packs.Files.csproj",
                @"..\..\identities\LouisAgent.Identities.An\LouisAgent.Identities.An.csproj"
            }));

        string packs = Path.Combine(TestPaths.RepoRoot, "packs/tools");
        var found = PackProjects()
            .SelectMany(f =>
                ForbiddenReferences(File.ReadAllText(f)).Select(r => $"{Path.GetRelativePath(packs, f)}: {r}"))
            .ToList();
        Assert.That(found, Is.Empty,
            "a pack references another pack or an identity (ADR 0027):\n" + string.Join("\n", found));
    }

    /// <summary>
    /// A pack references nothing under <c>evals/</c>, so it can follow the engine into a package without the evals
    /// coming along. What proves a pack lives in its own checks project, which points at the pack, never the reverse.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0073-packs-reference-no-evals.md">ADR 0073: packs reference no evals</seealso>
    [Test]
    public void NoPack_ReferencesTheEvals()
    {
        var found = PackProjects()
            .Where(f => ReferencesOf(File.ReadAllText(f)).Any(r => r.StartsWith("LouisAgent.Evals")))
            .Select(Path.GetFileName);

        Assert.That(found, Is.Empty);
    }

    /// <summary>
    /// Every host loads the project that picks the packs, so it names no checks or evals project: those reach the
    /// runner alone, and a host carries none of them.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0073-packs-reference-no-evals.md">ADR 0073: packs reference no evals</seealso>
    [Test]
    public void TheCatalogue_ReferencesNoChecksOrEvalsProject()
    {
        string csproj = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts",
            "LouisAgent.Coding.Catalog", "LouisAgent.Coding.Catalog.csproj"));

        Assert.That(ReferencesOf(csproj).Where(r => r.Contains(".Checks.") || r.Contains(".Evals")), Is.Empty);
    }

    /// <summary>
    /// The composition is what everything agrees on, so it names no pack and no identity: a tool author takes it and
    /// no product comes along. The host picks the packs.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
    [Test]
    public void TheComposition_NamesNoPackOrIdentity()
    {
        string csproj = File.ReadAllText(Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "src"),
            "LouisAgent.Composition.csproj", SearchOption.AllDirectories).Single());

        Assert.That(ReferencesOf(csproj).Where(r => r.Contains(".Packs.") || r.Contains(".Identities.")), Is.Empty);
    }

    /// <summary>
    /// Someone can take the tools without the evals, or not own the evals at all, so what proves a pack is never in the
    /// packs' folder: it sits in <c>packs/evals/</c>.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0073-packs-reference-no-evals.md">ADR 0073: packs reference no evals</seealso>
    [Test]
    public void ThePacksFolder_HoldsNoEvalsProject()
    {
        var found = Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "packs/tools"), "*.csproj",
                SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .Where(name => name!.EndsWith(".Checks.csproj") || name.EndsWith(".Evals.csproj") ||
                           name.EndsWith(".Judges.csproj"));

        Assert.That(found, Is.Empty);
    }

    /// <summary>Every project that is a pack.</summary>
    private static IEnumerable<string> PackProjects() =>
        Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "packs/tools"), "*.csproj",
            SearchOption.AllDirectories);

    /// <summary>
    /// The project files a csproj references, by file name, so a test reads the same on Linux, where a backslash isn't
    /// a folder separator.
    /// </summary>
    private static IEnumerable<string> ReferencesOf(string csproj) =>
        ProjectReference().Matches(csproj).Select(m => Path.GetFileName(m.Groups[1].Value.Replace('\\', '/')));

    /// <summary>
    /// A demo's identity, which its hosts load, leans only on the contracts, so it can follow the engine into a
    /// package with nothing else coming along.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0073-packs-reference-no-evals.md">ADR 0073: packs reference no evals</seealso>
    [TestCase("LouisAgent.Identities.Coding")]
    [TestCase("LouisAgent.Identities.Triage")]
    public void ADemosIdentity_ReferencesOnlyTheContracts(string identity)
    {
        string csproj = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/identity", identity,
            $"{identity}.csproj"));

        Assert.That(ReferencesOf(csproj), Is.EquivalentTo(new[] { "LouisAgent.Composition.csproj" }));
    }

    /// <summary>
    /// Someone reading core never meets a product, a shop or a country, not even in a comment or an example: those
    /// live in an identity or a pack, and core's examples use made-up names.
    /// </summary>
    [Test]
    public void CoresSource_NamesNoProduct()
    {
        string core = Path.Combine(TestPaths.RepoRoot, "src", "engine", "LouisAgent.Core");
        var found = Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") &&
                        !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Append(Path.Combine(core, "CLAUDE.md"))
            .SelectMany(f => File.ReadLines(f)
                .Select((line, i) => (Line: line, Number: i + 1))
                .Where(x => ProductName().IsMatch(x.Line))
                .Select(x => $"{Path.GetRelativePath(core, f).Replace('\\', '/')}:{x.Number}: {x.Line.Trim()}"))
            .ToList();
        Assert.That(found, Is.Empty,
            "core's source names a product, a shop or a country (CL15 step 5):\n" + string.Join("\n", found));
    }

    /// <summary>
    /// The shared fakes live in src/tests/shared/LouisAgent.Testing, so no test project leans on core's tests, and
    /// core's tests open their internals to nobody.
    /// </summary>
    /// <remarks>
    /// Without it, one test project's fakes (FakeChatClient, StubHandler, FakePrompts, TestPaths) quietly become
    /// another project's dependency.
    /// </remarks>
    [Test]
    public void NoTestProject_LeansOnCoresTests()
    {
        var leaning = SourceTree.Roots.Select(root => Path.Combine(TestPaths.RepoRoot, root))
            .Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories))
            .Where(f => File.ReadAllText(f).Contains("LouisAgent.Core.Tests.csproj", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(TestPaths.RepoRoot, f).Replace('\\', '/'))
            .ToList();
        Assert.That(leaning, Is.Empty, "a test project references core.tests; its fakes belong in LouisAgent.Testing");
        Assert.That(File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
                "src/tests/engine/LouisAgent.Core.Tests/LouisAgent.Core.Tests.csproj")),
            Does.Not.Contain("InternalsVisibleTo"));
    }

    /// <summary>
    /// The framework projects that still reference a demo or a pack. CL29.2 takes them off one at a time, and the list
    /// goes with its last entry.
    /// </summary>
    private static readonly HashSet<string> StillPointsOutside = [];

    /// <summary>
    /// A framework project ships as a package, and a package can't point at someone's project: the program that uses it
    /// names the packs, never the framework. A project that has stopped pointing out comes off the list. The
    /// framework's own site (<c>src/site/</c>, F124) ships no package and may use packs; <c>SiteBoundaryTests</c>
    /// holds it.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
    [Test]
    public void AFrameworkProject_ReferencesNoDemoOrPack()
    {
        string src = Path.Combine(TestPaths.RepoRoot, "src");
        var pointing = Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(file => !TestPaths.InTestProject(Path.GetRelativePath(src, file).Replace('\\', '/')))
            .Where(file => !Path.GetRelativePath(src, file).Replace('\\', '/')
                .StartsWith("site/", StringComparison.Ordinal))
            .Where(file => File.ReadAllLines(file).Any(PointsOutsideTheFramework))
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .ToHashSet();

        Assert.Multiple(() =>
        {
            Assert.That(pointing.Except(StillPointsOutside), Is.Empty, "it references a demo or a pack");
            Assert.That(StillPointsOutside.Except(pointing), Is.Empty, "it no longer does: take it off the list");
        });
    }

    /// <summary>Whether a project file's line references a project in a demo or among the packs.</summary>
    private static bool PointsOutsideTheFramework(string line)
    {
        string plain = line.Replace('\\', '/');
        return plain.Contains("<ProjectReference", StringComparison.Ordinal)
               && (plain.Contains("/demos/", StringComparison.Ordinal)
                   || plain.Contains("/packs/", StringComparison.Ordinal)
                   || plain.Contains("/packs/evals/", StringComparison.Ordinal));
    }

    /// <summary>
    /// A pack is just tools: it takes the contracts and nothing of the engine, so it ships as a package of its own.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
    [Test]
    public void APack_ReferencesTheContracts_NotTheEngine()
    {
        var found = Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "packs/tools"), "*.csproj",
                SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("LouisAgent.Core.csproj", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file));

        Assert.That(found, Is.Empty);
    }

    /// <summary>The breaks of core's layers a file's dependencies make, with the usings its project gives it.</summary>
    internal static IEnumerable<string> LayerBreaks(string file, CodeFile code, IEnumerable<Dependency> projectUsings)
    {
        string concern = FolderOf(file).Split('/')[0];
        if (!Layers.TryGetValue(concern, out int layer)) yield break;

        // Each folder of core the file reaches, once, by the first dependency that reaches it.
        var reached = code.Dependencies.Concat(projectUsings)
            .Select(dependency => (Folder: dependency.FolderUnder(RootNamespace), Dependency: dependency))
            .Where(reach => reach.Folder is not null)
            .DistinctBy(reach => reach.Folder);
        foreach (var (used, dependency) in reached)
        {
            if (Layers.TryGetValue(used!, out int usedLayer) && usedLayer > layer)
                yield return $"{file}: {concern} (layer {layer}) uses {used} (layer {usedLayer}), " +
                             $"{dependency.Kind} {dependency.Target}";
            if (concern is "Delegation" or "Web" && used is "Llm" or "Agent")
                yield return $"{file}: Tools uses {used}";
        }
    }

    /// <summary>
    /// The Prompting subfolders a file reaches that it may not: one other than the subfolder it sits in, however deep.
    /// A part of a name counts only when it is a folder on disk, since a name written out in full may end in a type
    /// at Prompting's top.
    /// </summary>
    internal static IEnumerable<string> PromptingBreaks(string file, CodeFile code,
        IEnumerable<Dependency> projectUsings, IReadOnlySet<string> subfolders)
    {
        string folder = FolderOf(file).Split('/')[0];
        return code.Dependencies.Concat(projectUsings)
            .Select(dependency => dependency.FolderUnder($"{RootNamespace}.Prompting"))
            .OfType<string>()
            .Where(subfolders.Contains)
            .Distinct()
            .Where(used => used != folder && used is not ("Messages" or "Languages"))
            .Select(used => $"Prompting/{file} uses Prompting.{used}");
    }

    /// <summary>The dependencies that reach a pack or an identity, which core and a pack may not.</summary>
    internal static IEnumerable<Dependency> PackOrIdentity(IEnumerable<Dependency> dependencies) =>
        dependencies.Where(dependency =>
            dependency.Reaches("LouisAgent.Packs") || dependency.Reaches("LouisAgent.Identities"));

    /// <summary>A product, a shop or a country that core must never name.</summary>
    [GeneratedRegex(@"\b(puls|checkers|south\s+africa|johannesburg)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ProductName();

    /// <summary>
    /// The references a csproj makes into <c>packs/</c> or <c>identities/</c>; core, a pack and the check contract
    /// may make none.
    /// </summary>
    internal static IReadOnlyList<string> ForbiddenReferences(string csproj) =>
        ProjectReference().Matches(csproj).Select(m => m.Groups[1].Value)
            .Where(include => PackOrIdentityPath().IsMatch(include))
            .ToList();

    /// <summary>
    /// The product words still in what the model reads from core, each "file: what": a new one fails, and so does one
    /// that's gone, so the list only ever shrinks.
    /// </summary>
    private static readonly HashSet<string> PendingProductText =
    [
        // CL15 step 3 moved Puls's files to its identity, split its protocol out of the shared guides, and took the
        // Puls names out of ToolMessage and the lookup agents' tools and South Africa out of GetToday (20 pieces); step
        // 4 moved the shops, whose area text named Puls, to its pack. Empty since: the cut held.
    ];

    /// <summary>
    /// What core's model-visible text may not name: the product, its country, or its Afrikaans briefing labels.
    /// </summary>
    private static readonly (string Label, Regex Pattern)[] ProductWords =
    [
        ("Puls", new Regex(@"\bpuls\b", RegexOptions.IgnoreCase)),
        ("South Africa", new Regex(@"South Africa")),
        ("Afrikaans briefing label", new Regex(@"Vir hoeveel|Wil hê|stemming")),
    ];

    /// <summary>What the model reads from core names no product, unless it's on the known list.</summary>
    [Test]
    public void CoresModelVisibleText_NamesNoProduct_BeyondThePendingList()
    {
        List<string> unexpected = ProductText().Where(v => !PendingProductText.Contains(v)).ToList();
        Assert.That(unexpected, Is.Empty,
            "Core's model-visible text names a product (CL15):\n" + string.Join("\n", unexpected));
    }

    /// <summary>A piece that's gone leaves the known list, so that list only shrinks too.</summary>
    [Test]
    public void ThePendingProductText_OnlyHoldsRealPieces()
    {
        HashSet<string> current = ProductText().ToHashSet();
        List<string> gone = PendingProductText.Where(p => !current.Contains(p)).ToList();
        Assert.That(gone, Is.Empty,
            "No longer there; remove them from PendingProductText:\n" + string.Join("\n", gone));
    }

    /// <summary>
    /// Every "file: word" where a product shows up in what the model reads: core's embedded prompts and the
    /// [Description] texts of its C# (tool descriptions, ToolMessage members).
    /// </summary>
    private static IEnumerable<string> ProductText()
    {
        string core = Path.Combine(TestPaths.RepoRoot, "src", "engine", "LouisAgent.Core");
        var pieces = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in TestPaths.PromptFiles(core))
            Add(file, File.ReadAllText(Path.Combine(core, file)));
        foreach (string file in Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            string descriptions = string.Join("\n",
                DescriptionText().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value));
            Add(Path.GetRelativePath(core, file), descriptions);
        }

        return pieces;

        // Notes each product word this text names, against its file.
        void Add(string file, string text)
        {
            foreach (var (label, pattern) in ProductWords)
                if (pattern.IsMatch(text))
                    pieces.Add($"{file.Replace('\\', '/')}: {label}");
        }
    }

    /// <summary>The path a csproj's ProjectReference points at.</summary>
    [GeneratedRegex(@"<ProjectReference\s+Include=""([^""]+)""")]
    private static partial Regex ProjectReference();

    /// <summary>A path into <c>packs/</c> or <c>identities/</c>, or to a sibling pack or identity.</summary>
    [GeneratedRegex(@"[\\/](packs|identities)[\\/]|^\.\.[\\/]LouisAgent\.(Packs|Identities)\.")]
    private static partial Regex PackOrIdentityPath();

    /// <summary>
    /// Everything inside a [Description(…)]: one literal, literals joined with +, or a multi-line raw string.
    /// </summary>
    [GeneratedRegex(@"\[Description\((.*?)\)\]", RegexOptions.Singleline)]
    private static partial Regex DescriptionText();
}
