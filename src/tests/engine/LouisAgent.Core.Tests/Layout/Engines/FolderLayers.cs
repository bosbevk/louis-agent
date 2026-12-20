using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Layout.Engines;

/// <summary>
/// An engine project's folders in layers, read strictly: a file may use its own top folder and anything under it, and
/// only the folders of a layer below its own, so two folders at one layer never use each other.
/// </summary>
/// <remarks>
/// A Specification: the rule is one object the test asks of every file, so the scan of the real project and each
/// made-up file are judged by exactly the same rule, and a fixture that passes proves what the scan holds.
/// </remarks>
/// <param name="RootNamespace">The project's root namespace, which its folders' namespaces start with.</param>
/// <param name="Layers">Each top folder's layer, the files at the root under <see cref="Root" />.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0010-folders-by-concern.md">ADR 0010: folders by concern</seealso>
/// <seealso href="https://martinfowler.com/apsupp/spec.pdf">Evans and Fowler: Specifications</seealso>
public sealed record FolderLayers(string RootNamespace, IReadOnlyDictionary<string, int> Layers)
{
    /// <summary>The name the table gives the files at the project's root, which sit in no folder.</summary>
    public const string Root = "(root)";

    /// <summary>The top folder a file sits in, by its path inside the project, or <see cref="Root" />.</summary>
    private static string ConcernOf(string file)
    {
        string folder = Path.GetDirectoryName(file)!.Replace('\\', '/');
        return folder.Length == 0 ? Root : folder.Split('/')[0];
    }

    /// <summary>
    /// The breaks a file's dependencies make, with the usings its project gives every file. A name counts as one of
    /// the project's folders only when the project is the engine project that owns it.
    /// </summary>
    public IEnumerable<string> BreaksOf(CodeFile code, IEnumerable<Dependency> projectUsings,
        EngineNamespaces owners)
    {
        string concern = ConcernOf(code.Where);
        if (!Layers.TryGetValue(concern, out int layer)) yield break;

        // Each folder of the project the file reaches, once, by the first dependency that reaches it.
        var reached = code.Dependencies.Concat(projectUsings)
            .Where(dependency => owners.OwnerOf(dependency.Target) == RootNamespace)
            .Select(dependency => (Folder: dependency.FolderUnder(RootNamespace), Dependency: dependency))
            .Where(reach => reach.Folder is not null && reach.Folder != concern)
            .DistinctBy(reach => reach.Folder);
        foreach (var (used, dependency) in reached)
        {
            if (!Layers.TryGetValue(used!, out int usedLayer) || usedLayer < layer) continue;

            string how = $"{dependency.Kind} {dependency.Target}";
            yield return $"{code.Where}: {concern} (layer {layer}) uses {used} (layer {usedLayer}), {how}";
        }
    }
}
