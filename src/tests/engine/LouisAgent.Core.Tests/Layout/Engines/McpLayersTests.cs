using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Layout.Engines;

/// <summary>
/// Keeps Core.Mcp's folders one way: a folder uses its own concern and the folders of a layer below, never a sibling
/// at its own layer and never one above, so no two of its folders use each other.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0010-folders-by-concern.md">ADR 0010: folders by concern</seealso>
public class McpLayersTests
{
    private const string RootNamespace = "LouisAgent.Core.Mcp";

    /// <summary>A type of a folder above, as a made-up file writes it out in full.</summary>
    private const string WrittenOut = "LouisAgent.Core.Mcp.Tools.ServerTool";

    // The root is the one exception: the folders below read its settings types, reaching them from their own
    // namespaces with no using, so a folder that uses the root without a using is never seen, and a using of the root
    // alone is let through. A partly written name is never seen either: Tools.ServerTool inside
    // LouisAgent.Core.Mcp.Config resolves through the enclosing namespace, with no using and no full name to read.
    /// <summary>Core.Mcp's folders, each at its layer: a folder may use only the ones of a lower layer.</summary>
    private static readonly FolderLayers Layers = new(RootNamespace, new Dictionary<string, int>
    {
        ["Messages"] = 0,
        ["Config"] = 1,
        ["Connecting"] = 1,
        ["Links"] = 1,
        ["Tools"] = 2,
        ["Listing"] = 3,
        [FolderLayers.Root] = 4,
    });

    /// <summary>Core and Core.Mcp as the engine projects, for a made-up file's names.</summary>
    private static readonly EngineNamespaces CoreAndMcp = new(["LouisAgent.Core", RootNamespace]);

    /// <summary>No file of Core.Mcp uses a folder at its own layer or above.</summary>
    [Test]
    public void NoFileOfCoreMcp_UsesAFolderAtItsLayerOrAbove()
    {
        var engine = EngineNamespaces.From(Path.Combine(TestPaths.RepoRoot, "src", "engine"));
        var usings = ProjectFile.For(Path.Combine(McpPath, "LouisAgent.Core.Mcp.csproj")).Usings.ToList();

        var found = McpCode().SelectMany(code => Layers.BreaksOf(code, usings, engine)).ToList();

        Assert.That(found, Is.Empty, $"Core.Mcp's folders run one way:\n{string.Join("\n", found)}");
    }

    /// <summary>Every folder of Core.Mcp has its layer, so none is left out of the rule.</summary>
    [Test]
    public void EveryFolderOfCoreMcp_HasItsLayer()
    {
        var folders = Directory.EnumerateDirectories(McpPath).Select(Path.GetFileName).OfType<string>()
            .Where(folder => folder is not ("bin" or "obj"));

        Assert.That(folders.Where(folder => !Layers.Layers.ContainsKey(folder)), Is.Empty);
    }

    /// <summary>
    /// A folder that uses a sibling at its own layer breaks the rule, though the sibling is no higher.
    /// </summary>
    [Test]
    public void ASiblingAtItsOwnLayer_BreaksIt()
    {
        var code = CodeFile.Parse(
            """
            using LouisAgent.Core.Mcp.Connecting;

            namespace LouisAgent.Core.Mcp.Links;

            public sealed class Sample;
            """, "Links/Sample.cs");

        Assert.That(Layers.BreaksOf(code, [], CoreAndMcp),
            Is.EqualTo(new[]
            {
                "Links/Sample.cs: Links (layer 1) uses Connecting (layer 1), Using LouisAgent.Core.Mcp.Connecting"
            }));
    }

    /// <summary>A name of a folder above written out in full, with no using, breaks the rule too.</summary>
    [Test]
    public void AWrittenOutName_WithNoUsing_BreaksIt()
    {
        var code = CodeFile.Parse(
            $$"""
              namespace LouisAgent.Core.Mcp.Config;

              public sealed class Sample
              {
                  private {{WrittenOut}}? _tool;
              }
              """, "Config/Sample.cs");

        Assert.That(Layers.BreaksOf(code, [], CoreAndMcp),
            Is.EqualTo(new[]
            {
                $"Config/Sample.cs: Config (layer 1) uses Tools (layer 2), QualifiedName {WrittenOut}"
            }));
    }

    /// <summary>A project's Using item of a folder above reaches every file, and breaks the rule in each.</summary>
    [Test]
    public void AProjectUsingOfAFolderAbove_BreaksIt()
    {
        var code = CodeFile.Parse("namespace LouisAgent.Core.Mcp.Config;\n\npublic sealed class Sample;",
            "Config/Sample.cs");
        Dependency[] projectUsings =
            [new("LouisAgent.Core.Mcp.Listing", DependencyKind.ProjectUsing, "LouisAgent.Core.Mcp.csproj:9")];

        Assert.That(Layers.BreaksOf(code, projectUsings, CoreAndMcp),
            Is.EqualTo(new[]
            {
                "Config/Sample.cs: Config (layer 1) uses Listing (layer 3), ProjectUsing LouisAgent.Core.Mcp.Listing"
            }));
    }

    /// <summary>
    /// A name core owns is core's, never a folder of Core.Mcp, though Core.Mcp has a folder of that name.
    /// </summary>
    [Test]
    public void ANameCoreOwns_IsNoFolderOfCoreMcp()
    {
        var code = CodeFile.Parse(
            """
            using LouisAgent.Core.Agent;
            using LouisAgent.Core.Config.Limits;

            namespace LouisAgent.Core.Mcp.Messages;

            public sealed class Sample;
            """, "Messages/Sample.cs");

        Assert.That(Layers.BreaksOf(code, [], CoreAndMcp), Is.Empty);
    }

    /// <summary>A subfolder that uses its parent stays in its own concern, so it breaks nothing.</summary>
    [Test]
    public void ASubfolderUsingItsParent_BreaksNothing()
    {
        var code = CodeFile.Parse(
            """
            using LouisAgent.Core.Mcp.Connecting;

            namespace LouisAgent.Core.Mcp.Connecting.Clients;

            public sealed class Sample;
            """, "Connecting/Clients/Sample.cs");

        Assert.That(Layers.BreaksOf(code, [], CoreAndMcp), Is.Empty);
    }

    /// <summary>Every C# file of Core.Mcp, by its path inside the project.</summary>
    private static IEnumerable<CodeFile> McpCode() =>
        Directory.EnumerateFiles(McpPath, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(McpPath, path).Replace('\\', '/'))
            .Where(file => !file.StartsWith("bin/") && !file.StartsWith("obj/"))
            .Order(StringComparer.Ordinal)
            .Select(file => CodeFile.Parse(File.ReadAllText(Path.Combine(McpPath, file)), file));

    /// <summary>Where Core.Mcp's source is.</summary>
    private static string McpPath => Path.Combine(TestPaths.RepoRoot, "src", "engine", "LouisAgent.Core.Mcp");
}
