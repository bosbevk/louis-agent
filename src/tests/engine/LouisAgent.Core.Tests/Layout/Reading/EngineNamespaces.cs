using System.Xml.Linq;

namespace LouisAgent.Core.Tests.Layout.Reading;

/// <summary>
/// The root namespace of every engine project, so a name is read as the project that owns it:
/// <c>LouisAgent.Core.Web.Abstractions.Choices</c> is that project's, not a folder of core's.
/// </summary>
/// <param name="Roots">Each engine project's root namespace.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record EngineNamespaces(IReadOnlyList<string> Roots)
{
    /// <summary>Reads the root namespace of each project in a folder of projects, such as <c>src/engine</c>.</summary>
    public static EngineNamespaces From(string engineFolder) =>
        new(Directory.EnumerateDirectories(engineFolder)
            .SelectMany(project => Directory.EnumerateFiles(project, "*.csproj"))
            .Select(RootOf)
            .ToList());

    /// <summary>The project a name belongs to: the longest root it starts with, or none.</summary>
    public string? OwnerOf(string name) =>
        Roots.Where(root => name == root || name.StartsWith($"{root}.", StringComparison.Ordinal))
            .MaxBy(root => root.Length);

    /// <summary>A project's root namespace, or its file's name when it doesn't set one, as MSBuild does.</summary>
    private static string RootOf(string projectFile) =>
        XDocument.Load(projectFile).Descendants("RootNamespace").Select(element => element.Value.Trim())
            .FirstOrDefault() ?? Path.GetFileNameWithoutExtension(projectFile);
}
