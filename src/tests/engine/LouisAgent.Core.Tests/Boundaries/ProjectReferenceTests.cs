using LouisAgent.Core.Tests.Layout;
using LouisAgent.Core.Tests.Layout.Reading;
using LouisAgent.Core.Tests.RepeatedNames.Scanning;

namespace LouisAgent.Core.Tests.Boundaries;

/// <summary>
/// What a project may reference, read from its project file: a pack stands on its own and takes the contracts, the
/// catalogue and the abstractions name no evals, pack or identity, no test project leans on core's tests, and no
/// framework project points at a demo or a pack.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: the folders say what ships</seealso>
public class ProjectReferenceTests
{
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
                <ProjectReference Include='..\LouisAgent.Packs.Git\LouisAgent.Packs.Git.csproj' />
                <ProjectReference PrivateAssets="all" Include="..\LouisAgent.Packs.Web\LouisAgent.Packs.Web.csproj" />
              </ItemGroup>
            </Project>
            """;
        Assert.That(ProjectFile.Parse(offending, "A.csproj").References
                .Where(found => found.ReachesAPackOrAnIdentity).Select(found => found.Target),
            Is.EqualTo(new[]
            {
                "LouisAgent.Packs.Files", "LouisAgent.Identities.An", "LouisAgent.Packs.Git", "LouisAgent.Packs.Web"
            }));

        var found = PackProjects()
            .SelectMany(project => project.References.Where(found => found.ReachesAPackOrAnIdentity))
            .Select(reference => reference.ToString())
            .ToList();
        Assert.That(found, Is.Empty,
            $"a pack references another pack or an identity (ADR 0027):\n{string.Join("\n", found)}");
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
            .SelectMany(project => project.References.Where(reference => reference.Reaches("LouisAgent.Evals")))
            .Select(reference => reference.ToString());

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
        var catalogue = ProjectFile.For(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts",
            "LouisAgent.Coding.Catalog", "LouisAgent.Coding.Catalog.csproj"));

        Assert.That(catalogue.References.Where(reference => reference.Names("Checks") || reference.Names("Evals")),
            Is.Empty);
    }

    /// <summary>
    /// The abstractions are what everything agrees on, so they name no pack and no identity: a tool author takes them
    /// and no product comes along. The host picks the packs.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
    [Test]
    public void TheAbstractions_NameNoPackOrIdentity()
    {
        var abstractions = ProjectFile.For(Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "src"),
            "LouisAgent.Abstractions.csproj", SearchOption.AllDirectories).Single());

        Assert.That(abstractions.References.Where(found => found.ReachesAPackOrAnIdentity), Is.Empty);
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

    /// <summary>Every project that is a pack, read.</summary>
    private static IEnumerable<ProjectFile> PackProjects() =>
        Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "packs/tools"), "*.csproj",
            SearchOption.AllDirectories).Select(ProjectFile.For);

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
        var project = ProjectFile.For(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/identity", identity,
            $"{identity}.csproj"));

        Assert.That(project.References.Select(reference => reference.Target),
            Is.EquivalentTo(new[] { "LouisAgent.Abstractions" }));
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
            .Where(project => !project.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(ProjectFile.For)
            .Where(project => project.References.Any(reference => reference.Target == "LouisAgent.Core.Tests"))
            .Select(project => project.Where)
            .ToList();
        Assert.That(leaning, Is.Empty, "a test project references core.tests; its fakes belong in LouisAgent.Testing");
        Assert.That(File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
                "src/tests/engine/LouisAgent.Core.Tests/LouisAgent.Core.Tests.csproj")),
            Does.Not.Contain("InternalsVisibleTo"));
    }

    /// <summary>
    /// The framework projects that still reference a demo or a pack, a ratchet that only shrinks; empty, it holds the
    /// rule whole.
    /// </summary>
    private static readonly HashSet<string> StillPointsOutside = [];

    /// <summary>
    /// A framework project ships as a package, and a package can't point at someone's project: the program that uses it
    /// names the packs, never the framework. A project that has stopped pointing out comes off the list. The
    /// framework's own site (<c>src/site/</c>) ships no package and may use packs; <c>SiteBoundaryTests</c>
    /// holds it. The test projects under <c>src/tests/</c> are no framework project, so a test fixture may stand on a
    /// real pack.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
    [Test]
    public void AFrameworkProject_ReferencesNoDemoOrPack()
    {
        string src = Path.Combine(TestPaths.RepoRoot, "src");
        var pointing = Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(file => !TestPaths.UnderTheTests(Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/')))
            .Where(file => !Path.GetRelativePath(src, file).Replace('\\', '/')
                .StartsWith("site/", StringComparison.Ordinal))
            .Where(file => ProjectFile.For(file).ReferencedFiles.Any(PointsOutsideTheFramework))
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .ToHashSet();

        Assert.Multiple(() =>
        {
            Assert.That(pointing.Except(StillPointsOutside), Is.Empty, "it references a demo or a pack");
            Assert.That(StillPointsOutside.Except(pointing), Is.Empty, "it no longer does: take it off the list");
        });
    }

    /// <summary>
    /// Whether a referenced project lives in a demo or among the packs, by its folder from the repo's root.
    /// </summary>
    private static bool PointsOutsideTheFramework(string referencedFile) =>
        referencedFile.StartsWith("demos/", StringComparison.Ordinal) ||
        referencedFile.StartsWith("packs/", StringComparison.Ordinal);

    /// <summary>The packs that read the web, and so take the web contracts beside the shared ones.</summary>
    private static readonly string[] WebPacks = ["LouisAgent.Packs.Web"];

    /// <summary>
    /// A pack is just tools: it takes the shared contracts, and the web contracts where it reads the web, and nothing
    /// of the engine, so it ships as a package of its own. The list says what a pack may lean on, not what it may not.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
    [Test]
    public void APack_ReferencesOnlyTheContractsItIsAllowed()
    {
        Assert.Multiple(() =>
        {
            foreach (var pack in PackProjects())
            {
                string name = Path.GetFileNameWithoutExtension(pack.Where);
                string[] allowed = WebPacks.Contains(name)
                    ? ["LouisAgent.Abstractions", "LouisAgent.Core.Web.Abstractions"]
                    : ["LouisAgent.Abstractions"];

                Assert.That(pack.References.Select(reference => reference.Target), Is.EquivalentTo(allowed), name);
            }
        });
    }
}
