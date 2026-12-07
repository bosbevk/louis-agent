using LouisAgent.Abstractions.Messages;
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

    /// <summary>Core as the only engine project, for a fixture that reads names under core's root alone.</summary>
    private static readonly EngineNamespaces CoreAlone = new([RootNamespace]);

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
        ["Audit"] = 2,
        ["Pricing"] = 2,
        ["Protocols"] = 2,
        ["Telemetry"] = 2,
        ["Agent"] = 3,
        ["Hosting"] = 4,
    };

    // The layout's known violations, a ratchet: a new violation fails, and so does an entry that no longer violates,
    // so the list can only shrink.
    private static readonly HashSet<string> Pending =
    [
    ];

    /// <summary>Core's layout holds: no file breaks it unless it's on the known list.</summary>
    [Test]
    public void NoViolations_BeyondThePendingList()
    {
        List<string> unexpected = Violations().Where(v => !Pending.Contains(v)).ToList();

        Assert.That(unexpected, Is.Empty,
            $"Layout violations (src/docs/CLAUDE.md, Project layout):\n{string.Join("\n", unexpected)}");
    }

    /// <summary>A fixed violation leaves the known list, so the list only ever shrinks.</summary>
    [Test]
    public void ThePendingList_OnlyHoldsRealViolations()
    {
        HashSet<string> current = Violations().ToHashSet();
        List<string> fixedAlready = Pending.Where(p => !current.Contains(p)).ToList();

        Assert.That(fixedAlready, Is.Empty,
            $"No longer violations; remove them from Pending:\n{string.Join("\n", fixedAlready)}");
    }

    /// <summary>
    /// A namespace only a Debug build gives a file breaks the layout, though the default build's is right.
    /// </summary>
    [Test]
    public void ANamespaceOnlyOneBuildGives_BreaksTheLayout()
    {
        var code = CodeFile.Parse(
            """
            #if DEBUG
            namespace LouisAgent.Core.Hosting;
            #else
            namespace LouisAgent.Core.Agent;
            #endif

            public sealed class Sample;
            """, "Agent/Sample.cs");

        Assert.That(NamespaceBreaks(code),
            Is.EqualTo(new[] { "Agent/Sample.cs: namespace LouisAgent.Core.Hosting, expected LouisAgent.Core.Agent" }));
    }

    /// <summary>
    /// A type in a second, sibling namespace breaks the layout, though the file's first namespace is its folder's.
    /// </summary>
    [Test]
    public void ATypeInASiblingNamespace_BreaksTheLayout()
    {
        var code = CodeFile.Parse(
            """
            namespace LouisAgent.Core.Agent
            {
            }

            namespace LouisAgent.Core.Hosting
            {
                public sealed class Sample
                {
                }
            }
            """, "Agent/Sample.cs");

        Assert.That(NamespaceBreaks(code),
            Is.EqualTo(new[] { "Agent/Sample.cs: namespace LouisAgent.Core.Hosting, expected LouisAgent.Core.Agent" }));
    }

    /// <summary>
    /// A type in an enclosing namespace breaks the layout, though the block nested in it is the folder's namespace.
    /// </summary>
    [Test]
    public void ATypeInAnEnclosingNamespace_BreaksTheLayout()
    {
        var code = CodeFile.Parse(
            """
            namespace LouisAgent.Core.Hosting
            {
                public sealed class Sample
                {
                }

                namespace Agent
                {
                }
            }
            """, "Hosting/Agent/Sample.cs");

        Assert.That(NamespaceBreaks(code),
            Is.EqualTo(new[]
            {
                "Hosting/Agent/Sample.cs: namespace LouisAgent.Core.Hosting, expected LouisAgent.Core.Hosting.Agent"
            }));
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

        Assert.That(LayerBreaks("Config/Sample.cs", code, [], CoreAlone), Has.One.Contains("uses Hosting (layer 4)"));
    }

    /// <summary>A project's Using item of a layer above reaches every file, and breaks the layers in each.</summary>
    [Test]
    public void AProjectUsingOfAHigherLayer_BreaksTheLayers()
    {
        var code = CodeFile.Parse("namespace LouisAgent.Core.Config;\n\npublic sealed class Sample;",
            "Config/Sample.cs");
        Dependency[] projectUsings = [new("LouisAgent.Core.Agent", DependencyKind.ProjectUsing, "Core.csproj:9")];

        Assert.That(LayerBreaks("Config/Sample.cs", code, projectUsings, CoreAlone),
            Has.One.Contains("uses Agent (layer 3)"));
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

        Assert.That(LayerBreaks("Config/Sample.cs", code, [], CoreAlone), Has.One.Contains("uses Hosting (layer 4)"));
    }

    /// <summary>
    /// A name another engine project owns is that project's, never one of core's folders, though it starts with
    /// core's root: the web contracts and Core.Web are not core's Web folder.
    /// </summary>
    [Test]
    public void ANameAnotherEngineProjectOwns_IsNoFolderOfCore()
    {
        var code = CodeFile.Parse(
            """
            using LouisAgent.Core.Web.Abstractions.Choices;
            using LouisAgent.Core.Web.Browsing;
            using LouisAgent.Core.Hosting;

            namespace LouisAgent.Core.Config;

            public sealed class Sample;
            """, "Config/Sample.cs");
        var owners = new EngineNamespaces([RootNamespace, "LouisAgent.Core.Web", "LouisAgent.Core.Web.Abstractions"]);

        Assert.That(LayerBreaks("Config/Sample.cs", code, [], owners),
            Is.EqualTo(new[]
            {
                "Config/Sample.cs: Config (layer 0) uses Hosting (layer 4), Using LouisAgent.Core.Hosting"
            }));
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

        Assert.That(PromptingBreaks("Sample.cs", code, [], new HashSet<string>
            {
                "Roles",
                "Messages"
            }),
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

        Assert.That(code.Dependencies.Where(dependency => dependency.ReachesAPackOrAnIdentity)
                .Select(dependency => dependency.Target),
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

            foreach (string namespaceBreak in NamespaceBreaks(code))
                yield return namespaceBreak;

            if (code.TopLevelTypes.Count > 1)
                yield return $"{code.Where}: {code.TopLevelTypes.Count} top-level types, one per file";

            if (!Layers.ContainsKey(concern))
                yield return $"{code.Where}: '{(folder.Length == 0 ? "(root)" : concern)}' isn't a concern folder";

            foreach (string layerBreak in LayerBreaks(code.Where, code, CoreProject.Value.Usings, Engine.Value))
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

    /// <summary>The root namespace of every engine project, read once from their project files.</summary>
    private static readonly Lazy<EngineNamespaces> Engine =
        new(() => EngineNamespaces.From(Path.Combine(TestPaths.RepoRoot, "src", "engine")));

    /// <summary>The folder a file inside core sits in, with forward slashes; the root is empty.</summary>
    private static string FolderOf(string file) => Path.GetDirectoryName(file)!.Replace('\\', '/');

    /// <summary>
    /// Inside Prompting/, the top never uses its subfolders, and Providers/ and Roles/ use only the top, never each
    /// other, so no cycle hides under the layers.
    /// </summary>
    /// <remarks>
    /// Two subfolders that use each other make a cycle the layer rule can't see, since both sit in one layer. Two
    /// folders every part may use: Messages/, because its enums are texts, not code under test, and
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
            """
            Prompting/: the top uses nothing below it but Messages/ and Languages/;
            a subfolder uses only itself, the top, Messages/ and Languages/
            """);
    }

    /// <summary>
    /// Core starts a process from a list of arguments, never one command-line string, so a value from the model can't
    /// be split into extra arguments.
    /// </summary>
    /// <remarks>
    /// Setting ProcessStartInfo.Arguments is the one way to build such a string, so this fails on it anywhere in core.
    /// Other types have an Arguments property too, so only a file that names a process's start counts.
    /// </remarks>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
    [Test]
    public void NoFileInCore_BuildsAProcessCommandLineAsOneString()
    {
        var found = CoreCode.Value.Where(code => code.SetsProcessArguments).Select(code => code.Where).ToList();
        string files = string.Join("\n", found);

        Assert.That(found, Is.Empty,
            $"Builds a command line as one string (ADR 0004); use ProcessRunner's argument list:\n{files}");
    }

    // ---- The cut. Core is the engine and names no identity, pack or product; a pack references no other pack
    // and no identity (ADR 0027); and core's model-visible text names no product, held by a ratchet like
    // Pending's. ----

    /// <summary>
    /// The engine never reaches for an identity or a pack, by reference or by namespace; the contracts are what they
    /// share.
    /// </summary>
    [Test]
    public void Core_ReferencesNoIdentityOrPack()
    {
        Assert.That(CoreProject.Value.Dependencies.Where(found => found.ReachesAPackOrAnIdentity)
                .Select(found => found.ToString()), Is.Empty,
            "core's csproj references an identity or a pack, or gives every file a using of one");

        var named = CoreCode.Value.SelectMany(code => code.Dependencies)
            .Where(found => found.ReachesAPackOrAnIdentity)
            .Select(found => found.ToString())
            .ToList();
        Assert.That(named, Is.Empty, "core names an identity's or a pack's namespace");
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
            $"core's source names a product, a shop or a country:\n{string.Join("\n", found)}");
    }

    /// <summary>Each namespace a build could give a file of core that isn't its folder's.</summary>
    internal static IEnumerable<string> NamespaceBreaks(CodeFile code)
    {
        string folder = FolderOf(code.Where);
        string expected = folder.Length == 0 ? RootNamespace : $"{RootNamespace}.{folder.Replace('/', '.')}";
        return code.Namespaces.Where(declared => declared != expected)
            .Select(declared => $"{code.Where}: namespace {declared ?? "(none)"}, expected {expected}");
    }

    /// <summary>
    /// The breaks of core's layers a file's dependencies make, with the usings its project gives it. A name counts as
    /// a folder of core only when core is the engine project that owns it.
    /// </summary>
    internal static IEnumerable<string> LayerBreaks(string file, CodeFile code, IEnumerable<Dependency> projectUsings,
        EngineNamespaces owners)
    {
        string concern = FolderOf(file).Split('/')[0];
        if (!Layers.TryGetValue(concern, out int layer)) yield break;

        // Each folder of core the file reaches, once, by the first dependency that reaches it.
        var reached = code.Dependencies.Concat(projectUsings)
            .Where(dependency => owners.OwnerOf(dependency.Target) == RootNamespace)
            .Select(dependency => (Folder: dependency.FolderUnder(RootNamespace), Dependency: dependency))
            .Where(reach => reach.Folder is not null)
            .DistinctBy(reach => reach.Folder);
        foreach (var (used, dependency) in reached)
        {
            if (Layers.TryGetValue(used!, out int usedLayer) && usedLayer > layer)
            {
                string how = $"{dependency.Kind} {dependency.Target}";
                yield return $"{file}: {concern} (layer {layer}) uses {used} (layer {usedLayer}), {how}";
            }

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

    /// <summary>A product, a shop or a country that core must never name.</summary>
    [GeneratedRegex(@"\b(puls|checkers|south\s+africa|johannesburg)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ProductName();

    /// <summary>
    /// The product words still in what the model reads from core, each "file: what": a new one fails, and so does one
    /// that's gone, so the list only ever shrinks.
    /// </summary>
    private static readonly HashSet<string> PendingProductText =
    [
        // Empty: core's model-visible text names no product.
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
            $"Core's model-visible text names a product:\n{string.Join("\n", unexpected)}");
    }

    /// <summary>A piece that's gone leaves the known list, so that list only shrinks too.</summary>
    [Test]
    public void ThePendingProductText_OnlyHoldsRealPieces()
    {
        HashSet<string> current = ProductText().ToHashSet();
        List<string> gone = PendingProductText.Where(p => !current.Contains(p)).ToList();
        Assert.That(gone, Is.Empty,
            $"No longer there; remove them from PendingProductText:\n{string.Join("\n", gone)}");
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

    /// <summary>
    /// Everything inside a [Description(…)]: one literal, literals joined with +, or a multi-line raw string.
    /// </summary>
    [GeneratedRegex(@"\[Description\((.*?)\)\]", RegexOptions.Singleline)]
    private static partial Regex DescriptionText();
}
